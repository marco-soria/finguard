using System.Reflection;
using System.Text.RegularExpressions;
using FinGuard.Advisory.Features.Refinement;
using Microsoft.EntityFrameworkCore;
using static FinGuard.ArchitectureTests.FinGuardAssemblies;

namespace FinGuard.ArchitectureTests;

// The model narrator's boundaries (ADR-0006, ADR-0015, ADR-0020).
public sealed partial class AdvisoryModelRulesTests
{
    private const string AdvisoryAssembly = "FinGuard.Advisory";
    private const string InfrastructureNamespace = "FinGuard.Advisory.Infrastructure";

    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly string[] ModelPackagePrefixes =
        ["Microsoft.Agents.", "OllamaSharp", "CommunityToolkit.Aspire.OllamaSharp", "Microsoft.Extensions.AI", "OpenAI"];

    // Keyless model access (D-414): no key credential type in code and no key setting in configuration.
    private static readonly string[] KeyCredentialTypes = ["System.ClientModel.ApiKeyCredential", "Azure.AzureKeyCredential"];

    [Fact]
    public void Assemblies_OtherThanAdvisory_DoNotReferenceModelPackages()
    {
        var violations = All
            .Where(a => a.GetName().Name != AdvisoryAssembly)
            .SelectMany(a => a.GetReferencedAssemblies()
                .Where(r => IsModelPackage(r.Name!))
                .Select(r => $"{a.GetName().Name} -> {r.Name}"))
            .ToList();

        Assert.True(violations.Count == 0, $"Only FinGuard.Advisory may use model packages: {string.Join("; ", violations)}");
    }

    [Fact]
    public void AdvisoryTypes_OutsideInfrastructure_DoNotUseModelTypes()
    {
        var advisoryTypes = Architecture.Types.Where(t => t.Assembly.Name.Split(',')[0] == AdvisoryAssembly).ToList();
        // Not vacuous: the adapter itself does depend on Agent Framework types.
        Assert.Contains(advisoryTypes, t => t.Namespace.FullName == InfrastructureNamespace
                                            && t.Dependencies.Any(d => IsModelPackage(d.Target.FullName)));

        var violations = advisoryTypes
            .Where(t => !t.Namespace.FullName.StartsWith(InfrastructureNamespace, StringComparison.Ordinal))
            .SelectMany(t => t.Dependencies
                .Where(d => IsModelPackage(d.Target.FullName))
                .Select(d => $"{t.FullName} -> {d.Target.FullName}"))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.True(violations.Count == 0,
            $"Agent Framework, OpenAI and Ollama types belong in {InfrastructureNamespace}: {string.Join("; ", violations)}");
    }

    [Fact]
    public void Types_Anywhere_UseNoKeyCredential()
    {
        var violations = Architecture.Types
            .SelectMany(t => t.Dependencies
                .Where(d => KeyCredentialTypes.Contains(d.Target.FullName, StringComparer.Ordinal))
                .Select(d => $"{t.FullName} -> {d.Target.FullName}"))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.True(violations.Count == 0, $"Models are reached with Entra tokens only: {string.Join("; ", violations)}");
    }

    [Fact]
    public void AppSettings_Anywhere_HoldNoKeySetting()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "FinGuard.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var files = Directory.GetFiles(Path.Combine(root.FullName, "src"), "appsettings*.json", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p is "bin" or "obj" or "node_modules"))
            .ToList();
        Assert.NotEmpty(files);

        var violations = files.Where(f => KeySetting().IsMatch(File.ReadAllText(f))).ToList();

        Assert.True(violations.Count == 0, $"No API key settings (D-414): {string.Join("; ", violations)}");
    }

    [Fact]
    public void RefineNarrativeHandler_Always_HasNoDbContextDependency()
    {
        // Pins "the model never runs inside a transaction": Wolverine opens one only for handlers that use a DbContext.
        var handler = typeof(RefineNarrativeHandler);
        var dependencies = handler.GetConstructors(Declared).SelectMany(c => c.GetParameters()).Select(p => p.ParameterType)
            .Concat(handler.GetMethods(Declared).SelectMany(m => m.GetParameters()).Select(p => p.ParameterType))
            .Concat(handler.GetFields(Declared).Select(f => f.FieldType));

        Assert.DoesNotContain(dependencies, t => t.IsSubclassOf(typeof(DbContext)));
    }

    [Fact]
    public void AdvisoryMessages_ToString_CarryNoText()
    {
        const string Secret = "SECRET-NARRATIVE-TEXT";
        var messages = Modules["Advisory"].GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(m => m.Name == "Handle" && m.GetParameters().Length > 0)
            .Select(m => m.GetParameters()[0].ParameterType)
            .Where(t => t.Assembly.GetName().Name == AdvisoryAssembly)
            .Distinct();

        var violations = messages
            .Select(t => (Type: t, Text: Instantiate(t, Secret).ToString()!))
            .Where(x => x.Text.Contains(Secret, StringComparison.Ordinal))
            .Select(x => x.Type.FullName)
            .ToList();

        Assert.True(violations.Count == 0, $"Message ToString() must carry identifiers only: {string.Join("; ", violations)}");
    }

    [GeneratedRegex("""
        "[^"]*(ApiKey|AccessKey|api-key|api_key)[^"]*"\s*:
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KeySetting();

    private static bool IsModelPackage(string name) =>
        ModelPackagePrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal));

    // The widest constructor, every string set to the marker and every other value to its default.
    private static object Instantiate(Type type, string marker)
    {
        var constructor = type.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
        var arguments = constructor.GetParameters()
            .Select(p => p.ParameterType == typeof(string) ? marker
                : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null)
            .ToArray();
        return constructor.Invoke(arguments);
    }
}
