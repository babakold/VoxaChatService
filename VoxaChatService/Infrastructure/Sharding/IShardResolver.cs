namespace VoxaChatService.Infrastructure.Sharding;

public interface IShardResolver
{
    ShardItem ResolveByRoomId(Guid roomId);
}