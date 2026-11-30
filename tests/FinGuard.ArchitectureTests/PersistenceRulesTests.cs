using Microsoft.EntityFrameworkCore;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static FinGuard.ArchitectureTests.FinGuardAssemblies;

namespace FinGuard.ArchitectureTests;

// One shared NpgsqlDataSource for every module (D-351): only BuildingBlocks configures Npgsql for EF.
public sealed class PersistenceRulesTests
{
    [Fact]
    public void UseNpgsql_OutsideBuildingBlocks_IsNotCalled()
    {
        var rule = Types().That().DoNotResideInAssembly(BuildingBlocksAssembly)
            .Should().NotDependOnAny(typeof(NpgsqlDbContextOptionsBuilderExtensions))
            .Because("module DbContexts call UseModuleNpgsql with the shared data source, never a connection string");

        var violations = rule.Evaluate(Architecture).Where(r => !r.Passed).Select(r => r.Description).ToList();

        Assert.True(violations.Count == 0, string.Join("; ", violations));
    }
}
