
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace VoxaChatService.Infrastructure.Sharding;

internal sealed class ConsistentHashRing
{
    // حلقه: کلیدهای مرتب‌شده روی UINT64 → مقصد شارد
    private readonly SortedDictionary<ulong, ShardItem> _ring = new();
    private readonly List<ShardItem> _shards = new();
    private readonly int _replicas;

    public ConsistentHashRing(IEnumerable<ShardItem> shards, int replicas)
    {
        _replicas = replicas;
        foreach (var s in shards)
            AddShard(s);
    }

    public void AddShard(ShardItem shard)
    {
        _shards.Add(shard);
        // برای هر شارد N تا virtual node می‌سازیم
        for (int i = 0; i < _replicas; i++)
        {
            var key = Hash64($"{shard.Name}#{i}");
            _ring[key] = shard;
        }
    }

    public void RemoveShard(ShardItem shard)
    {
        _shards.Remove(shard);
        for (int i = 0; i < _replicas; i++)
        {
            var key = Hash64($"{shard.Name}#{i}");
            _ring.Remove(key);
        }
    }

    // پیدا کردن نزدیک‌ترین نود در جهت ساعتگرد
    public ShardItem GetNode(ulong key)
    {
        if (_ring.Count == 0)
            throw new InvalidOperationException("Hash ring is empty.");

        // اولین کلیدی که >= key باشد
        foreach (var kv in _ring)
            if (kv.Key >= key)
                return kv.Value;

        // اگر پیدا نشد، رَپ به ابتدای حلقه
        return _ring.First().Value;
    }

    public ShardItem GetNode(string data) => GetNode(Hash64(data));
    public ShardItem GetNode(Guid id) => GetNode(Hash64(id));

    // هش پایدار 64 بیتی از string
    private static ulong Hash64(string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
        using var md5 = MD5.Create();
        var h = md5.ComputeHash(bytes); // 16 بایت
        // 8 بایت اول → ulong (little-endian)
        return ((ulong)h[0]) | ((ulong)h[1] << 8) | ((ulong)h[2] << 16) | ((ulong)h[3] << 24) |
               ((ulong)h[4] << 32) | ((ulong)h[5] << 40) | ((ulong)h[6] << 48) | ((ulong)h[7] << 56);
    }

    // هش پایدار 64 بیتی از Guid
    private static ulong Hash64(Guid g)
    {
        var b = g.ToByteArray(); // 16 بایت
        // 8 بایت اول → ulong
        return ((ulong)b[0]) | ((ulong)b[1] << 8) | ((ulong)b[2] << 16) | ((ulong)b[3] << 24) |
               ((ulong)b[4] << 32) | ((ulong)b[5] << 40) | ((ulong)b[6] << 48) | ((ulong)b[7] << 56);
    }
}
