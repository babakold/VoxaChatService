using Microsoft.EntityFrameworkCore;
using VoxaChatService.Data;

namespace VoxaChatService.Infrastructure.Sharding;

public class ShardedChatContextFactory
{
    private readonly IShardResolver _resolver;

    public ShardedChatContextFactory(IShardResolver resolver) => _resolver = resolver;

    public VoxaChatDbContext CreateByRoomId(Guid roomId)
    {
        var shard = _resolver.ResolveByRoomId(roomId);

        var options = new DbContextOptionsBuilder<VoxaChatDbContext>()
            .UseSqlServer(shard.ConnectionString)
            .EnableDetailedErrors()
            .EnableSensitiveDataLogging(false)
            .Options;

        return new VoxaChatDbContext(options);
    }
}
