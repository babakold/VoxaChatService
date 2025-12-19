
using StackExchange.Redis;

namespace VoxaChatService.Services.Auth;

public interface ITokenStore
{
    Task StoreRefreshTokenAsync(Guid userId, string refreshToken, DateTime expires);
    Task<bool> ValidateRefreshTokenAsync(Guid userId, string refreshToken);
    Task InvalidateRefreshTokenAsync(Guid userId, string refreshToken);
}

public class RedisTokenStore : ITokenStore
{
    private readonly IDatabase _db;
    public RedisTokenStore(IConnectionMultiplexer mux) => _db = mux.GetDatabase();

    public async Task StoreRefreshTokenAsync(Guid userId, string refreshToken, DateTime expires)
    {
        var key = $"rt:{userId}:{refreshToken}";
        var ttl = expires - DateTime.UtcNow;
        await _db.StringSetAsync(key, "1", ttl);
    }

    public Task<bool> ValidateRefreshTokenAsync(Guid userId, string refreshToken)
    {
        var key = $"rt:{userId}:{refreshToken}";
        return _db.KeyExistsAsync(key);
    }

    public Task InvalidateRefreshTokenAsync(Guid userId, string refreshToken)
    {
        var key = $"rt:{userId}:{refreshToken}";
        return _db.KeyDeleteAsync(key);
    }
}
