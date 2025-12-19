
using StackExchange.Redis;
using System.Text.Json;
using VoxaChatService.Contracts;

namespace VoxaChatService.Infrastructure.Caching;

public interface IRoomCache
{
    Task<IReadOnlyList<MessageResponse>?> GetRecentAsync(Guid roomId, int limit);
    Task SeedRecentAsync(Guid roomId, IReadOnlyList<MessageResponse> messages);
    Task AppendRecentAsync(Guid roomId, MessageResponse message);
}

public class RoomCache : IRoomCache
{
    private readonly IDatabase _db;
    private const int MaxKeep = 200;     // حداکثر تعداد پیام‌های اخیر در کش
    private const int TtlMinutes = 60;   // TTL کش

    public RoomCache(IConnectionMultiplexer mux) => _db = mux.GetDatabase();

    private static string Key(Guid roomId) => $"room:{roomId}:recent";

    public async Task<IReadOnlyList<MessageResponse>?> GetRecentAsync(Guid roomId, int limit)
    {
        var key = Key(roomId);
        var val = await _db.StringGetAsync(key);
        if (val.IsNullOrEmpty) return null;

        var list = JsonSerializer.Deserialize<List<MessageResponse>>(val!) ?? new();
        if (list.Count > limit)
        {
            // TTL تمدید پویا در هر دسترسی
            await _db.KeyExpireAsync(key, TimeSpan.FromMinutes(30));
            return list.Take(limit).ToList();
        }
        return list;
    }

    public async Task SeedRecentAsync(Guid roomId, IReadOnlyList<MessageResponse> messages)
    {
        var trimmed = messages
            .OrderBy(m => m.SentAt) // از قدیمی به جدید
            .TakeLast(MaxKeep)
            .ToList();

        var json = JsonSerializer.Serialize(trimmed);
        await _db.StringSetAsync(Key(roomId), json, TimeSpan.FromMinutes(TtlMinutes));
    }

    public async Task AppendRecentAsync(Guid roomId, MessageResponse message)
    {
        var key = Key(roomId);
        List<MessageResponse> list;
        var val = await _db.StringGetAsync(key);
        if (val.IsNullOrEmpty)
            list = new List<MessageResponse>();
        else
            list = JsonSerializer.Deserialize<List<MessageResponse>>(val!) ?? new();

        list.Add(message);
        if (list.Count > MaxKeep)
            list = list.Skip(list.Count - MaxKeep).ToList();

        var json = JsonSerializer.Serialize(list);
        await _db.StringSetAsync(key, json, TimeSpan.FromMinutes(TtlMinutes));
    }
}
