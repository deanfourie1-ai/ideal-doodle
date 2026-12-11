using BcReleasePlanPortal.Domain;
using BcReleasePlanPortal.Domain.Matching;
using Microsoft.EntityFrameworkCore;

namespace BcReleasePlanPortal.Data;

/// <summary>
/// "What's new since…": roadmap items Microsoft published, and changes to known items, since a date.
/// Answers the recurring "re-run the check" question from the portal's own data.
/// <para>
/// A new item is dated by Microsoft's own modified date where there is one, not by when this portal
/// first stored it: ingesting into a fresh database would otherwise make every item look new today.
/// Learn deprecations have no Microsoft date, so they're dated by first ingest.
/// </para>
/// </summary>
public sealed class WhatsNewService(IDbContextFactory<BcReleasePlanDbContext> contextFactory, TimeProvider timeProvider)
{
    public enum EntryKind
    {
        New,
        Changed,
    }

    public sealed record Entry(RoadmapItem Item, EntryKind Kind, DateTimeOffset Date, IReadOnlyList<ChangeEvent> Changes, int CustomersAffected)
    {
        public bool IsUrgent => Item.ChangeType is RoadmapChangeType.BreakingChange or RoadmapChangeType.Deprecation or RoadmapChangeType.Retirement;
    }

    public async Task<IReadOnlyList<Entry>> ListAsync(int days, CancellationToken ct = default)
    {
        var since = timeProvider.GetUtcNow().AddDays(-days);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var items = await db.RoadmapItems.AsNoTracking().ToListAsync(ct);
        var events = (await db.ChangeEvents.AsNoTracking().ToListAsync(ct)).Where(e => e.DetectedAt >= since).ToList();
        var affected = (await db.CustomerItems.AsNoTracking().ToListAsync(ct))
            .Where(ci => ci.MatchScore >= MatchScorer.CandidateThreshold || ci.Decision != CustomerItemDecision.Undecided)
            .GroupBy(ci => ci.RoadmapItemId)
            .ToDictionary(g => g.Key, g => g.Count());

        return Build(items, events, affected, since);
    }

    /// <summary>
    /// Newest first. An item that is both new and changed in the window shows once, as new — its
    /// changes are part of it arriving.
    /// </summary>
    public static IReadOnlyList<Entry> Build(
        IReadOnlyList<RoadmapItem> items,
        IReadOnlyList<ChangeEvent> eventsInWindow,
        IReadOnlyDictionary<Guid, int> customersAffected,
        DateTimeOffset since)
    {
        var entries = new List<Entry>();
        var eventsByItem = eventsInWindow.GroupBy(e => e.RoadmapItemId).ToDictionary(g => g.Key, g => g.OrderBy(e => e.DetectedAt).ToList());

        foreach (var item in items)
        {
            var published = PublishedAt(item);
            var customers = customersAffected.GetValueOrDefault(item.Id);
            if (published >= since)
            {
                entries.Add(new Entry(item, EntryKind.New, published, [], customers));
            }
            else if (eventsByItem.TryGetValue(item.Id, out var changes))
            {
                entries.Add(new Entry(item, EntryKind.Changed, changes[^1].DetectedAt, changes, customers));
            }
        }

        return entries
            .OrderByDescending(e => e.Date)
            .ThenBy(e => e.Item.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>When Microsoft published the item, as near as the data says: the earlier of their modified date and our first sight of it.</summary>
    public static DateTimeOffset PublishedAt(RoadmapItem item) =>
        item.SourceModifiedAt is { } modified && modified < item.FirstSeenAt ? modified : item.FirstSeenAt;
}
