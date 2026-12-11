using System.Text.RegularExpressions;

namespace BcReleasePlanPortal.Domain.Matching;

/// <summary>
/// The countries a roadmap item is limited to, read from its title. Since October 2026 Microsoft
/// publishes many country-specific BC items ("USA - Manually upload 1099 forms to the IRIS",
/// "Enable electronic invoicing in France", "[US] Match Shopify tax lines…", "Use Payment Practices
/// in the UK localization"). An empty set means the item isn't country-specific. Title only: a
/// description often lists countries as examples without being limited to them.
/// Codes are ISO 3166-1 alpha-2, the same as <see cref="CustomerEnvironment.Country"/>.
/// </summary>
public static partial class CountryScope
{
    private static readonly (string Code, Regex Pattern)[] Countries =
    [
        ("US", Words(@"USA?|United States|U\.S\.")),
        ("CA", Words("Canada|Canadian")),
        ("MX", Words("Mexico|Mexican")),
        ("GB", Words("UK|United Kingdom|British")),
        ("AU", Words("Australia|Australian")),
        ("NZ", Words("New Zealand")),
        ("DE", Words("Germany|German")),
        ("AT", Words("Austria|Austrian")),
        ("CH", Words("Switzerland|Swiss")),
        ("FR", Words("France|French")),
        ("BE", Words("Belgium|Belgian")),
        ("NL", Words("Netherlands|Dutch")),
        ("NO", Words("Norway|Norwegian")),
        ("SE", Words("Sweden|Swedish")),
        ("DK", Words("Denmark|Danish")),
        ("FI", Words("Finland|Finnish")),
        ("IS", Words("Iceland|Icelandic")),
        ("ES", Words("Spain|Spanish")),
        ("IT", Words("Italy|Italian")),
        ("CZ", Words("Czechia|Czech")),
        ("IN", Words("India|Indian")),
    ];

    public static IReadOnlySet<string> Of(string title)
    {
        var text = ProductPrefix().Replace(title, "");
        return Countries.Where(c => c.Pattern.IsMatch(text)).Select(c => c.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Case-sensitive on purpose: "US" the country, not "us" the pronoun.</summary>
    private static Regex Words(string alternatives) =>
        new($@"(?<![\w.])(?:{alternatives})(?![\w])", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    [GeneratedRegex(@"^Dynamics 365 Business Central:\s*")]
    private static partial Regex ProductPrefix();
}
