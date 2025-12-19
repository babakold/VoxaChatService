namespace VoxaChatService.Infrastructure.Sharding;

public class ShardingOptions
{
    public int Replicas { get; set; } = 128; // تعداد virtual node برای هر شارد
    public List<ShardItem> Shards { get; set; } = new();
}

public class ShardItem
{
    public string Name { get; set; } = default!;
    public string ConnectionString { get; set; } = default!;
    public override string ToString() => Name;
}