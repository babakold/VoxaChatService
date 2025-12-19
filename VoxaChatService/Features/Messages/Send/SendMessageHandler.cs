
using MediatR;
using Microsoft.EntityFrameworkCore;
using VoxaChatService.Contracts;
using VoxaChatService.Domain;
using VoxaChatService.Infrastructure.Caching;
using VoxaChatService.Infrastructure.Idempotency;
using VoxaChatService.Contracts;
using VoxaChatService.Domain;
using VoxaChatService.Data;
using VoxaChatService.Infrastructure.Monitoring;
using MassTransit;
using Voxa.Contracts.Messaging;
using VoxaChatService.Infrastructure.Sharding;

namespace VoxaChatService.Features.Messages.Send;

public class SendMessageHandler : IRequestHandler<SendMessageCommand, MessageResponse>
{
    //private readonly VoxaChatDbContext _db;
    private readonly IRoomCache _cache;
    private readonly IRequestStore _reqStore;
    private readonly IPublishEndpoint _publish;
    private readonly ShardedChatContextFactory _factory;

    public SendMessageHandler(IRoomCache cache, IRequestStore reqStore, IPublishEndpoint publish, ShardedChatContextFactory factory)
    {
        //_db = db;
        _cache = cache;
        _reqStore = reqStore;
        _publish = publish;
        _factory = factory;
    }

    public async Task<MessageResponse> Handle(SendMessageCommand cmd, CancellationToken ct)
    {

        await using var _db = _factory.CreateByRoomId(cmd.Request.RoomId);

        var req = cmd.Request;

        // Idempotency: اگر این کلید قبلاً پردازش شده، همان نتیجه را برگردان
        var existing = await _reqStore.GetResultAsync<MessageResponse>(req.IdempotencyKey);
        if (existing is not null) return existing;

        var roomExists = await _db.Rooms.AnyAsync(r => r.Id == req.RoomId, ct);
        if (!roomExists) throw new InvalidOperationException("Room not found");

        using var transaction = await _db.Database.BeginTransactionAsync(ct);

        var msg = new Message
        {
            Id = Guid.NewGuid(),
            RoomId = req.RoomId,
            SenderId = cmd.UserId,
            Content = req.Content,
            IdempotencyKey = req.IdempotencyKey,
            SentAt = DateTime.UtcNow
        };

        _db.Messages.Add(msg);
        await _db.SaveChangesAsync(ct);

        VoxaMetrics.MessagesSent.Add(1);

        var response = new MessageResponse(msg.Id, msg.RoomId, msg.SenderId, msg.Content, msg.SentAt);

        await _publish.Publish<IMessageSent>(new
        {
            MessageId = msg.Id,
            RoomId = msg.RoomId,
            SenderId = msg.SenderId,
            Content = msg.Content,
            SentAt = msg.SentAt
        }, ct);

        await transaction.CommitAsync(ct);

        // Cache invalidation: لیست اخیر اتاق را پاک/به‌روزرسانی کن
        await _cache.AppendRecentAsync(msg.RoomId, response);

        // ذخیره نتیجه برای Idempotency
        await _reqStore.StoreResultAsync(req.IdempotencyKey, response, ttlMinutes: 10);

        return response;
    }
}
