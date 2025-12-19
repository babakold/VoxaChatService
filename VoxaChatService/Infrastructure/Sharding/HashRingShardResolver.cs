using Microsoft.Extensions.Options;

namespace VoxaChatService.Infrastructure.Sharding;

public class HashRingShardResolver : IShardResolver
{
    private readonly ConsistentHashRing _ring;

    public HashRingShardResolver(IOptions<ShardingOptions> opt)
    {
        if (opt.Value.Shards is null || opt.Value.Shards.Count == 0)
            throw new InvalidOperationException("No shards configured.");
        var replicas = opt.Value.Replicas > 0 ? opt.Value.Replicas : 128;
        _ring = new ConsistentHashRing(opt.Value.Shards, replicas);
    }

    public ShardItem ResolveByRoomId(Guid roomId) => _ring.GetNode(roomId);
}
