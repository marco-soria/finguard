namespace FinGuard.Tenancy.Features.Onboarding;

/// <summary>
/// Creates a tenant for a signed-in identity that has none (D-373). Not a Wolverine message: no tenant exists yet, so
/// the endpoint calls <see cref="OnboardOrganizationHandler"/> directly (ADR-0018).
/// </summary>
internal sealed record OnboardOrganization(string Issuer, string Subject, string? OrganizationName)
{
    // The organization name is tenant data and the subject identifies a person: neither goes to logs (D-373).
    public override string ToString() => $"{nameof(OnboardOrganization)} {{ }}";
}

/// <summary>The onboarding form: one field.</summary>
public sealed record OnboardingRequest(string? OrganizationName);
