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
}
