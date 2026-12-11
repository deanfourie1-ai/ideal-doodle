using BcReleasePlanPortal.Data;
using BcReleasePlanPortal.Domain;
using Xunit;

namespace BcReleasePlanPortal.Ingest.Tests;

public class WhatsNewTests
{
    private static readonly DateTimeOffset Today = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Since = Today.AddDays(-30);

    private static RoadmapItem Item(string title, DateTimeOffset firstSeen, DateTimeOffset? modified) => new()
    {
        Id = Guid.NewGuid(),
        ExternalId = title,
        Product = "bc",
        Title = title,
        PayloadHash = "",
        FirstSeenAt = firstSeen,
        SourceModifiedAt = modified,
    };

    [Fact]
    public void A_fresh_database_does_not_make_old_items_look_new()
    {
        // Ingested today, but Microsoft published it on 30 September.
        var old = Item("old", Today, new DateTimeOffset(2026, 9, 30, 0, 0, 0, TimeSpan.Zero));
        var recent = Item("recent", Today, new DateTimeOffset(2026, 11, 13, 0, 0, 0, TimeSpan.Zero));

        var entries = WhatsNewService.Build([old, recent], [], new Dictionary<Guid, int>(), Since);

        var entry = Assert.Single(entries);
        Assert.Same(recent, entry.Item);
        Assert.Equal(WhatsNewService.EntryKind.New, entry.Kind);
    }

    [Fact]
    public void A_learn_deprecation_is_dated_by_first_ingest()
    {
        var deprecation = Item("29.2/item-substitution", Today.AddDays(-2), modified: null);

        var entry = Assert.Single(WhatsNewService.Build([deprecation], [], new Dictionary<Guid, int>(), Since));

        Assert.Equal(Today.AddDays(-2), entry.Date);
    }

    [Fact]
    public void A_known_item_with_changes_in_the_window_shows_as_changed_with_its_changes()
    {
        var item = Item("known", Today.AddDays(-90), Today.AddDays(-90));
        var change = new ChangeEvent { RoadmapItemId = item.Id, Field = "GaDate", OldValue = "2026-10-01", NewValue = "2027-04-01", DetectedAt = Today.AddDays(-3) };

        var entry = Assert.Single(WhatsNewService.Build([item], [change], new Dictionary<Guid, int> { [item.Id] = 2 }, Since));

        Assert.Equal(WhatsNewService.EntryKind.Changed, entry.Kind);
        Assert.Equal(change.DetectedAt, entry.Date);
        Assert.Single(entry.Changes);
        Assert.Equal(2, entry.CustomersAffected);
    }

    [Fact]
    public void Newest_first()
    {
        var a = Item("a", Today.AddDays(-20), Today.AddDays(-20));
        var b = Item("b", Today.AddDays(-5), Today.AddDays(-5));

        var entries = WhatsNewService.Build([a, b], [], new Dictionary<Guid, int>(), Since);

        Assert.Equal(["b", "a"], entries.Select(e => e.Item.Title));
    }
}
