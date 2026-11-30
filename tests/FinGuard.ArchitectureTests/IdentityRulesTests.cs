using FinGuard.Tenancy;

namespace FinGuard.ArchitectureTests;

// Identity rules (ADR-0018, D-370, D-375).
public sealed class IdentityRulesTests
{
    [Fact]
    public void ApiDependencies_Always_ExcludeMicrosoftIdentityWeb()
    {
        // The test output holds the Api's whole dependency closure, transitive packages included.
        var found = Directory.GetFiles(AppContext.BaseDirectory, "Microsoft.Identity.Web*.dll")
            .Select(Path.GetFileName)
            .ToList();

        Assert.True(found.Count == 0,
            $"Token validation uses JwtBearer only, no Microsoft.Identity.Web (D-370): {string.Join(", ", found)}");
    }

    [Fact]
    public void TenancyUserMapping_Always_HasNoPersonalDataProperties()
    {
        // D-375: tenancy.users keeps issuer, subject and timestamps only.
        var user = typeof(TenancyModule).Assembly.GetType("FinGuard.Tenancy.Persistence.User", throwOnError: true)!;
        string[] forbidden = ["email", "mail", "name", "phone", "address"];

        var violations = user.GetProperties()
            .Select(p => p.Name)
            .Where(p => forbidden.Any(f => p.Contains(f, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        Assert.True(violations.Count == 0, $"tenancy.users stores no personal data: {string.Join(", ", violations)}");
    }
}
