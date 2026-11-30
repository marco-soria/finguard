using System.ComponentModel.DataAnnotations;

namespace FinGuard.Tenancy;

/// <summary>The <c>Tenancy</c> section, validated on start. Values live in <c>appsettings*.json</c>.</summary>
public sealed class TenancyOptions
{
    public const string SectionName = "Tenancy";

    /// <summary>Self-service onboarding stops at this many tenants to bound the demo database (D-373, R-61).</summary>
    [Range(1, int.MaxValue)]
    public int MaxTenants { get; set; }
}
