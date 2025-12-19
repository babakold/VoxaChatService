using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Serilog;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Voxa.Contracts.Messaging;
using VoxaChatService.Features.Realtime;

namespace Voxa.Worker.Consumers;


public class RealtimeCacheOptions
{
    /// <summary>حداکثر تعداد پیام‌هایی که برای هر اتاق در کش نگه می‌داریم.</summary>
    public int MaxKeep { get; set; } = 200;

    /// <summary>TTL کش پیام‌های اخیر هر اتاق.</summary>
    public TimeSpan Ttl { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>TTL کلید idempotency برای جلوگیری از پردازش دوباره‌ی یک پیام تحویل‌شده.</summary>
    public TimeSpan IdempotencyTtl { get; set; } = TimeSpan.FromHours(6);
}

/// <summary>
/// مدل پاسخ پیام برای کلاینت‌ها (همان چیزی که به SignalR می‌فرستیم
/// و در کش نگه می‌داریم). اگر قبلاً MessageResponse تعریف کرده‌ای،
/// می‌توانی همان را جایگزین کنی.
/// </summary>
public record MessagePayload(Guid MessageId, Guid RoomId, Guid SenderId, string Content, DateTime SentAt);


public class MessageSentConsumer : IConsumer<IMessageSent>
{

    private readonly IHubContext<ChatHub> _hub;

    public MessageSentConsumer(IHubContext<ChatHub> hub, IDatabase redis, ILogger<MessageSentConsumer> log)
    {
        _hub = hub;
        _redis = redis;
        _log = log;
    }

    private readonly IDatabase _redis;
    private readonly ILogger<MessageSentConsumer> _log;
    private readonly RealtimeCacheOptions _opt;

    public async Task Consume(ConsumeContext<IMessageSent> context)
    {
        var msg = context.Message;

        // ---- (1) Idempotency: اگر قبلاً این پیام را پردازش کرده‌ایم، برگرد
        // کلید: evt:{MessageId}
        var idemKey = $"evt:{msg.MessageId:N}";
        // SETNX = فقط اگر وجود ندارد ست کن (Atomic)
        var set = await _redis.StringSetAsync(idemKey, "1", _opt.IdempotencyTtl, When.NotExists);
        if (!set)
        {
            _log.LogDebug("Skip duplicate deliver for MessageId={MessageId}", msg.MessageId);
            return;
        }

        try
        {
            // ---- (2) آپدیت کش لیست پیام‌های اخیر اتاق
            // کلید: room:{RoomId}:recent
            var roomKey = $"room:{msg.RoomId:N}:recent";

            // می‌خواهیم لیست JSON را با آیتم جدید آپدیت/Trim کنیم
            List<MessagePayload> list;
            var val = await _redis.StringGetAsync(roomKey);

            if (val.IsNullOrEmpty)
            {
                list = new List<MessagePayload>(_opt.MaxKeep);
            }
            else
            {
                list = JsonSerializer.Deserialize<List<MessagePayload>>(val!) ?? new List<MessagePayload>(_opt.MaxKeep);
            }

            // افزودن پیام جدید
            var payload = new MessagePayload(msg.MessageId, msg.RoomId, msg.SenderId, msg.Content, msg.SentAt);
            list.Add(payload);

            // Trim تا MaxKeep
            if (list.Count > _opt.MaxKeep)
            {
                // آخرین MaxKeep آیتم را نگه دار
                var skip = list.Count - _opt.MaxKeep;
                list = list.Skip(skip).ToList();
            }

            // ذخیره مجدد با TTL
            var json = JsonSerializer.Serialize(list);
            await _redis.StringSetAsync(roomKey, json, _opt.Ttl);

            // ---- (3) Broadcast با SignalR به گروه اتاق
            // کلاینت‌ها handler ای مثل ReceiveMessage دارند
            await _hub.Clients
                      .Group(msg.RoomId.ToString())
                      .SendAsync("ReceiveMessage", new
                      {
                          msg.MessageId,
                          msg.RoomId,
                          msg.SenderId,
                          msg.Content,
                          msg.SentAt
                      });

            _log.LogInformation("Broadcasted message {MessageId} to room {RoomId}", msg.MessageId, msg.RoomId);
        }
        catch (Exception ex)
        {
            // اگر خطا بدیم، MassTransit بر اساس سیاست‌های Retry/Nack خودش دوباره تلاش می‌کند
            _log.LogError(ex, "Failed to process IMessageSent for MessageId={MessageId}", msg.MessageId);
            throw; // مهم: rethrow تا Retry اعمال شود
        }
    }
}
