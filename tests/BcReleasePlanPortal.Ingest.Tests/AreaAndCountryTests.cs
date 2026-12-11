using System.Text.Json;
using BcReleasePlanPortal.Domain;
using BcReleasePlanPortal.Domain.Matching;
using BcReleasePlanPortal.Ingest.Normalization;
using Xunit;

namespace BcReleasePlanPortal.Ingest.Tests;

/// <summary>Real titles from the roadmap feed, October and November 2026.</summary>
public class AreaAndCountryTests
{
    private static readonly List<Customer> Samples = JsonSerializer.Deserialize<List<Customer>>(File.ReadAllText("Samples/customers.sample.json"))!;
    private static Customer Dutch => Samples.Single(c => c.Name.StartsWith("Northgate"));

    [Theory]
    [InlineData("Dynamics 365 Business Central: Finance - Use batch totals for payment journals", "Finance")]
    [InlineData("Dynamics 365 Business Central: Reporting and data analysis - Use new APIs for getting the PDF of a document report", "Reporting and data analysis")]
    [InlineData("Dynamics 365 Business Central: E-Documents - Self-billing enablement", "E-Documents")]
    [InlineData("E-Documents - Exchange EDI documents", "E-Documents")]
    [InlineData("Dynamics 365 Business Central: Data mirroring to Microsoft Fabric", null)]
    public void Reads_Microsofts_product_area_from_the_title(string title, string? area) =>
        Assert.Equal(area, RuleBasedModuleClassifier.AreaOf(title));

    [Fact]
    public void A_mapped_area_tags_the_module_even_without_keywords()
    {
        var result = new RuleBasedModuleClassifier().Classify(
            "Dynamics 365 Business Central: Expense Agent - Add tags for expenses as submitter", "Tag expenses.", []);

        Assert.Contains("Finance", result.Modules);
        Assert.True(result.Confident);
    }

    [Theory]
    [InlineData("Dynamics 365 Business Central: USA - Manually upload 1099 forms to the IRIS", "US")]
    [InlineData("Dynamics 365 Business Central: Ecommerce - [US] Match Shopify tax lines to tax jurisdictions", "US")]
    [InlineData("Dynamics 365 Business Central: Country and regional - Enable electronic invoicing in France", "FR")]
    [InlineData("Dynamics 365 Business Central: Norway - Install Norwegian localization as an extension to the base app", "NO")]
    [InlineData("Dynamics 365 Business Central: Country and regional - Use Payment Practices in the UK localization", "GB")]
    [InlineData("Dynamics 365 Business Central: Country and regional - Comply with Australian Payment Times Reporting bill", "AU")]
    public void Reads_the_country_an_item_is_limited_to(string title, string country) =>
        Assert.Equal([country], CountryScope.Of(title));

    [Theory]
    [InlineData("Dynamics 365 Business Central: Finance - Multiple VAT numbers for a vendor")]
    [InlineData("Dynamics 365 Business Central: Copilot and agents - Let us help you design agents")]
    public void Items_without_a_country_are_not_country_specific(string title) =>
        Assert.Empty(CountryScope.Of(title));

    [Fact]
    public void A_country_specific_item_never_matches_a_customer_elsewhere()
    {
        var item = new RoadmapItem
        {
            ExternalId = "573624",
            Product = "bc",
            PayloadHash = "",
            Title = "Dynamics 365 Business Central: USA - Automate employee payments with ACH bank integration",
            ChangeType = RoadmapChangeType.Deprecation,
            Modules = ["Finance", "Purchasing", "Sales"],
            TriagedAt = DateTimeOffset.UtcNow,
        };

        var result = MatchScorer.Score(item, Dutch);

        Assert.Equal(0, result.Score);
        Assert.Contains(result.Reasons, r => r.Contains("only applies in US"));
    }

    [Fact]
    public void A_localisation_item_for_their_country_is_a_candidate_on_its_own()
    {
        var item = new RoadmapItem
        {
            ExternalId = "x",
            Product = "bc",
            PayloadHash = "",
            Title = "Dynamics 365 Business Central: Netherlands - Report VAT in the new Dutch format",
            ChangeType = RoadmapChangeType.Enhancement,
        };

        var result = MatchScorer.Score(item, Dutch);

        Assert.True(result.IsCandidate);
        Assert.Contains(result.Reasons, r => r.Contains("specific to NL"));
    }

    [Fact]
    public void A_localisation_moving_to_an_extension_is_a_behaviour_change() =>
        Assert.Equal(RoadmapChangeType.BehaviourChange, new RuleBasedChangeClassifier().Classify(
            "Dynamics 365 Business Central: France - Install French localization as an extension to the base app",
            "The French localization becomes an extension.").ChangeType);
}
