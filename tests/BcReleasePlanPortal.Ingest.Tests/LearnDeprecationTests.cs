using BcReleasePlanPortal.Domain;
using BcReleasePlanPortal.Ingest.Learn;
using BcReleasePlanPortal.Ingest.Normalization;
using Xunit;

namespace BcReleasePlanPortal.Ingest.Tests;

/// <summary>Against the real deprecated-features page captured live on 2026-10-06.</summary>
public class LearnDeprecationTests
{
    private const string PageUrl = "https://learn.microsoft.com/en-us/dynamics365/business-central/dev-itpro/upgrade/deprecated-features-w1";

    private static IReadOnlyList<LearnDeprecation> Parse() =>
        HttpLearnPageSource.ParseDeprecatedFeatures(File.ReadAllText("Fixtures/learn_deprecated_features_w1.html"), PageUrl).Items;

    [Fact]
    public void Parses_every_feature_section_back_to_2021()
    {
        var items = Parse();

        Assert.Equal(33, items.Count);
        Assert.Contains(items, i => i.WaveYear == 2021);
    }

    [Fact]
    public void Takes_the_version_from_a_wave_heading_that_prints_it()
    {
        var amc = Assert.Single(Parse(), i => i.Title == "AMC Fundamentals app (removal)");

        Assert.Equal("30.0", amc.Version);
        Assert.Equal((2027, 1), (amc.WaveYear, amc.WaveNumber));
        Assert.Equal("Replaced", amc.State);
        Assert.Equal(PageUrl + "#amc-fundamentals-app-removal", amc.Url);
        Assert.Contains("AMC-owned app", amc.Description);
    }

    [Fact]
    public void Derives_the_version_when_the_wave_heading_omits_it()
    {
        var warning = Assert.Single(Parse(), i => i.Title == "Finance reports API (beta) (warning)");

        Assert.Equal("29.0", warning.Version);
    }

    [Theory]
    [InlineData(2022, 2, "21.0")]
    [InlineData(2026, 1, "28.0")]
    [InlineData(2026, 2, "29.0")]
    [InlineData(2027, 1, "30.0")]
    public void Wave_to_version_matches_the_versions_Microsoft_prints(int year, int wave, string expected)
    {
        Assert.Equal(expected, HttpLearnPageSource.VersionForWave(year, wave));
    }

    [Fact]
    public void Folds_a_multi_row_section_into_one_item()
    {
        var packages = Assert.Single(Parse(), i => i.Title.StartsWith("Configuration packages", StringComparison.Ordinal));

        Assert.Contains("\n\n", packages.Description);
    }

    [Fact]
    public void Page_without_wave_sections_is_reported_unavailable()
    {
        var result = HttpLearnPageSource.ParseDeprecatedFeatures("<html><body><main><h2>Something else</h2></main></body></html>", PageUrl);

        Assert.False(result.Available);
    }

    [Theory]
    [InlineData("Finance reports API (beta) (removal)", "Replaced", RoadmapChangeType.Retirement)]
    [InlineData("Finance reports API (beta) (warning)", "Replaced", RoadmapChangeType.Deprecation)]
    [InlineData("XBRL reporting", "Removed", RoadmapChangeType.Retirement)]
    [InlineData("Subcontracting Worksheet moved to the Subcontracting app", "Moved", RoadmapChangeType.BehaviourChange)]
    [InlineData("Peppol BIS 2.0 and Peppol BIS 2.1 are replaced by Peppol BIS 3.0", "Replaced", RoadmapChangeType.Deprecation)]
    public void Change_type_comes_from_the_pages_own_wording(string title, string state, RoadmapChangeType expected)
    {
        var source = new LearnDeprecation(title, PageUrl, 2027, 1, "30.0", state, "");

        Assert.Equal(expected, LearnDeprecationNormalizer.ClassifyChange(source));
    }

    [Fact]
    public void Normalizes_to_a_confident_planned_item_dated_to_its_wave()
    {
        var source = new LearnDeprecation("Finance reports API (beta) (removal)", PageUrl + "#x", 2027, 1, "30.0", "Replaced", "Use the Analytics API instead.");

        var item = new LearnDeprecationNormalizer(new RuleBasedModuleClassifier()).Normalize(source, "bc", currentMajorVersion: 29, DateTimeOffset.UtcNow);

        Assert.Equal(RoadmapItemSource.LearnDeprecation, item.Source);
        Assert.Equal("30.0/finance-reports-api-beta-removal", item.ExternalId);
        Assert.Equal(RoadmapChangeType.Retirement, item.ChangeType);
        Assert.Equal(RoadmapItemStatus.Planned, item.Status);
        Assert.Equal("30.0", item.TargetVersion);
        Assert.Equal(new DateOnly(2027, 4, 1), item.GaDate);
        Assert.Contains("Dev/API", item.Modules);
        Assert.False(item.NeedsConfirmation);
    }

    [Fact]
    public void The_same_feature_warning_and_removal_are_separate_items()
    {
        var items = Parse().Where(i => i.Title.StartsWith("Finance reports API", StringComparison.Ordinal)).ToList();

        Assert.Equal(2, items.Select(LearnDeprecationNormalizer.ExternalIdFor).Distinct().Count());
    }

    /// <summary>
    /// Learn added a monthly section in December 2026, between the 30.0 and 2026 wave 2 sections. Text as
    /// published (MicrosoftDocs/dynamics365smb-devitpro-pb, ms.date 11/16/2026), reduced to one section.
    /// </summary>
    private const string MonthlySectionHtml = """
        <main>
        <h2 id="changes-in-2027-release-wave-1-version-300">Changes in 2027 release wave 1 (version 30.0)</h2>
        <h3 id="amc-fundamentals-app-removal">AMC Fundamentals app (removal)</h3>
        <table><thead><tr><th>Moved, Removed, or Replaced?</th><th>Why?</th></tr></thead>
        <tbody><tr><td>Replaced</td><td>The Microsoft-published app will be removed.</td></tr></tbody></table>
        <h2 id="changes-in-december-2026-version-292">Changes in December 2026 (version 29.2)</h2>
        <h3 id="item-substitution-suggestions-with-copilot">Item substitution suggestions with Copilot</h3>
        <table><thead><tr><th>Moved, removed, or replaced?</th><th>Why?</th></tr></thead>
        <tbody><tr><td>Replaced</td><td>Starting December 2, 2026, Copilot item substitution suggestions won't be available.</td></tr></tbody></table>
        <h2 id="changes-in-2026-release-wave-2">Changes in 2026 release wave 2</h2>
        <h3 id="finance-reports-api-beta-warning">Finance reports API (beta) (warning)</h3>
        <table><thead><tr><th>Moved, Removed, or Replaced?</th><th>Why?</th></tr></thead>
        <tbody><tr><td>Replaced</td><td>Obsolete pending.</td></tr></tbody></table>
        </main>
        """;

    [Fact]
    public void Parses_a_monthly_section_as_its_minor_update()
    {
        var items = HttpLearnPageSource.ParseDeprecatedFeatures(MonthlySectionHtml, PageUrl).Items;

        Assert.Equal(3, items.Count);
        var copilot = Assert.Single(items, i => i.Title == "Item substitution suggestions with Copilot");
        Assert.Equal("29.2", copilot.Version);
        Assert.Equal((2026, 2), (copilot.WaveYear, copilot.WaveNumber));
        Assert.Equal(new DateOnly(2026, 12, 1), copilot.EffectiveMonth);
        Assert.Null(items.Single(i => i.Title.StartsWith("AMC", StringComparison.Ordinal)).EffectiveMonth);
    }

    [Fact]
    public void A_monthly_item_takes_effect_in_its_month_and_is_urgent()
    {
        var copilot = HttpLearnPageSource.ParseDeprecatedFeatures(MonthlySectionHtml, PageUrl).Items
            .Single(i => i.Title == "Item substitution suggestions with Copilot");

        var item = new LearnDeprecationNormalizer(new RuleBasedModuleClassifier()).Normalize(copilot, "bc", currentMajorVersion: 29, DateTimeOffset.UtcNow);

        Assert.Equal(new DateOnly(2026, 12, 1), item.GaDate);
        Assert.Equal("29.2", item.TargetVersion);
        Assert.Equal(RoadmapItemStatus.Ga, item.Status);
        Assert.Equal("29.2/item-substitution-suggestions-with-copilot", item.ExternalId);
        Assert.True(item.ChangeType is RoadmapChangeType.Deprecation or RoadmapChangeType.Retirement);
    }

    [Theory]
    [InlineData("Changes in December 2026", "29.2", 2026, 2)]
    [InlineData("Changes in October 2026", "29.0", 2026, 2)]
    [InlineData("Changes in February 2027", "29.4", 2026, 2)]
    [InlineData("Changes in May 2027", "30.1", 2027, 1)]
    [InlineData("Changes in March 2027 (version 29.5)", "29.5", 2026, 2)]
    public void Derives_the_version_of_a_monthly_heading(string heading, string version, int waveYear, int waveNumber)
    {
        var parsed = HttpLearnPageSource.ParseSectionHeading(heading);

        Assert.NotNull(parsed);
        Assert.Equal((version, waveYear, waveNumber), (parsed.Value.Version, parsed.Value.Year, parsed.Value.Number));
    }

    [Fact]
    public void Ignores_headings_that_are_neither_a_wave_nor_a_month() =>
        Assert.Null(HttpLearnPageSource.ParseSectionHeading("See also"));
}
