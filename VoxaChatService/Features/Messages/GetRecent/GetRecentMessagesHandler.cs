
using MediatR;
using Microsoft.EntityFrameworkCore;
using VoxaChatService.Contracts;
using VoxaChatService.Infrastructure.Caching;
using VoxaChatService.Contracts;
using VoxaChatService.Data;
using System.Diagnostics;
using VoxaChatService.Infrastructure.Monitoring;
using System.Linq;

namespace VoxaChatService.Features.Messages.GetRecent;

public class GetRecentMessagesHandler : IRequestHandler<GetRecentMessagesQuery, PagedMessagesResponse>
{
    private readonly VoxaChatDbContext _db;
    private readonly IRoomCache _cache;

    public GetRecentMessagesHandler(VoxaChatDbContext db, IRoomCache cache)
    {
        _db = db; _cache = cache;
    }

    public async Task<PagedMessagesResponse> Handle(GetRecentMessagesQuery q, CancellationToken ct)
    {

        var sw = Stopwatch.StartNew();

        var req = q.Request;
        var limit = Math.Clamp(req.Limit <= 0 ? 50 : req.Limit, 1, 200);

        // قدم اول: تلاش از کش
        var fromCache = await _cache.GetRecentAsync(req.RoomId, limit);
        if (fromCache is not null && fromCache.Count > 0)
        {
            // اگر before خواسته نشده، کش کفایت می‌کند
            if (req.Before is null)
            {
                var cursorCached = fromCache.Last().SentAt.ToUniversalTime().ToString("O");
                return new PagedMessagesResponse(fromCache, cursorCached);
            }
        }

        //// DB fallback: آخرین پیام‌ها (یا قبل از زمان تعیین‌شده)
        //var baseQuery = _db.Messages
        //    .AsNoTracking()
        //    .Where(m => m.RoomId == req.RoomId);

        var items = new List<MessageResponse>();

        if (req.Before is null)
        {
           var tempItems = await RecentCompiled(_db, req.RoomId, limit)
                .ToListAsync(ct);
           items.AddRange(tempItems);
        }
        else
        {
            var beforeUtc = req.Before.Value.ToUniversalTime();
            var tempItems = await RecentBeforeCompiled(_db, req.RoomId, beforeUtc, limit)
                .ToListAsync(ct);
            items.AddRange(tempItems);

        }

        // 3) اگر از DB خواندیم و before نداشتیم، کش را Seed کن (Cache-aside)
        if (req.Before is null && items.Count > 0)
        {
            // نتایج را به ترتیب قدیمی → جدید در کش نگه می‌داریم
            var ordered = items.OrderBy(m => m.SentAt).ToList();
            await _cache.SeedRecentAsync(req.RoomId, ordered);
        }

        // 4) محاسبه‌ی cursor (بر اساس آخرین آیتمِ لیستِ نزولی)
        var cursor = items.Count > 0
            ? items.Last().SentAt.ToUniversalTime().ToString("O")
            : null;

        sw.Stop();
        VoxaMetrics.RecentReadLatency.Record(sw.Elapsed.TotalMilliseconds);

        return new PagedMessagesResponse(items, cursor);
    }

    static readonly Func<VoxaChatDbContext, Guid, int, IAsyncEnumerable<MessageResponse>> RecentCompiled =
    EF.CompileAsyncQuery((VoxaChatDbContext db, Guid roomId, int limit) =>
        db.Messages.AsNoTracking()
          .Where(m => m.RoomId == roomId)
          .OrderByDescending(m => m.SentAt)
          .Take(limit)
          .Select(m => new MessageResponse(m.Id, m.RoomId, m.SenderId, m.Content, m.SentAt)));

    private static readonly Func<VoxaChatDbContext, Guid, DateTime, int, IAsyncEnumerable<MessageResponse>> RecentBeforeCompiled =
            EF.CompileAsyncQuery((VoxaChatDbContext db, Guid roomId, DateTime beforeUtc, int limit) =>
                db.Messages.AsNoTracking()
                  .Where(m => m.RoomId == roomId && m.SentAt < beforeUtc)
                  .OrderByDescending(m => m.SentAt)
                  .Take(limit)
                  .Select(m => new MessageResponse(m.Id, m.RoomId, m.SenderId, m.Content, m.SentAt)));
}
