
using StackExchange.Redis;
using System.Text.Json;

namespace VoxaChatService.Infrastructure.Idempotency;

public interface IRequestStore
{
    Task<T?> GetResultAsync<T>(string idemKey);
    Task StoreResultAsync<T>(string idemKey, T result, int ttlMinutes);
}

public class RequestStore : IRequestStore
{
    private readonly IDatabase _db;
    public RequestStore(IConnectionMultiplexer mux) => _db = mux.GetDatabase();

    private static string Key(string idemKey) => $"idem:{idemKey}";

    public async Task<T?> GetResultAsync<T>(string idemKey)
    {
        var val = await _db.StringGetAsync(Key(idemKey));
        if (val.IsNullOrEmpty) return default;
        return JsonSerializer.Deserialize<T>(val!);
    }

    public Task StoreResultAsync<T>(string idemKey, T result, int ttlMinutes)
    {
        var json = JsonSerializer.Serialize(result);
        return _db.StringSetAsync(Key(idemKey), json, TimeSpan.FromMinutes(ttlMinutes));
    }
}
