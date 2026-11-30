using System.Text;
using System.Text.RegularExpressions;
using FinGuard.BuildingBlocks.Results;

namespace FinGuard.Tenancy.Features.Onboarding;

/// <summary>
/// The organization name rule (D-373): NFC-normalized and trimmed, 2–100 characters, Unicode letters and combining
/// marks, digits, spaces and <c>.,&amp;'()-</c>. It starts with a letter or digit, so no formula trigger (<c>=</c>,
/// <c>+</c>, <c>-</c>, <c>@</c>) or punctuation can lead. Control characters never match.
/// </summary>
internal static partial class OrganizationName
{
    public const string InvalidCode = "Tenancy.Onboarding.InvalidOrganizationName";

    // Fixed message: never echoes the submitted value (D-115).
    private const string InvalidMessage =
        "The organization name must be 2 to 100 characters: letters, digits, spaces and . , & ' ( ) -, starting with a letter or digit.";

    public static Result<string> Parse(string? value)
    {
        var name = (value ?? string.Empty).Normalize(NormalizationForm.FormC).Trim();
        return Pattern().IsMatch(name) ? name : Error.Validation(InvalidCode, InvalidMessage);
    }

    // \z, not $: $ would accept a trailing newline.
    [GeneratedRegex(@"^[\p{L}\p{Nd}][\p{L}\p{M}\p{Nd} .,&'()\-]{1,99}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
