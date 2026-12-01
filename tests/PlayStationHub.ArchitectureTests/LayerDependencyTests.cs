using System.Reflection;
using System.Xml.Linq;

namespace PlayStationHub.ArchitectureTests;

/// <summary>
/// Enforces the dependency direction of the modular monolith, both on declared project references
/// (covers projects that are still empty) and on the assemblies compiled code actually uses.
/// </summary>
public sealed class LayerDependencyTests
{
    private static readonly Dictionary<string, string[]> AllowedProjectReferences = new()
    {
        ["PlayStationHub.Domain"] = [],
        ["PlayStationHub.Application"] = ["PlayStationHub.Domain"],
        ["PlayStationHub.Infrastructure"] = ["PlayStationHub.Application", "PlayStationHub.Domain"],
        ["PlayStationHub.Integrations.PlayStation"] = ["PlayStationHub.Application", "PlayStationHub.Domain"],
        ["PlayStationHub.Integrations.Chiaki"] = ["PlayStationHub.Application", "PlayStationHub.Domain"],
        ["PlayStationHub.Integrations.Psn"] = ["PlayStationHub.Application", "PlayStationHub.Domain"],
        ["PlayStationHub.AI.Domain"] = ["PlayStationHub.Domain"],
        ["PlayStationHub.AI.Policies"] = ["PlayStationHub.AI.Domain", "PlayStationHub.Domain"],
        ["PlayStationHub.AI.Application"] = ["PlayStationHub.AI.Domain", "PlayStationHub.AI.Policies", "PlayStationHub.Application", "PlayStationHub.Domain"],
        ["PlayStationHub.AI.Tools"] = ["PlayStationHub.AI.Application", "PlayStationHub.AI.Domain", "PlayStationHub.AI.Policies", "PlayStationHub.Application", "PlayStationHub.Domain"],
        ["PlayStationHub.AI.Infrastructure"] = ["PlayStationHub.AI.Application", "PlayStationHub.AI.Domain", "PlayStationHub.Application", "PlayStationHub.Domain"],
    };

    public static TheoryData<string> BackendProjects()
    {
        var data = new TheoryData<string>();
        foreach (var directory in Directory.EnumerateDirectories(BackendDirectory()))
        {
            data.Add(Path.GetFileName(directory));
        }

        return data;
    }

    [Fact]
    public void Every_backend_project_has_a_dependency_rule()
    {
        var projects = Directory.EnumerateDirectories(BackendDirectory()).Select(Path.GetFileName).Where(p => p != "PlayStationHub.Api");
        Assert.All(projects, project => Assert.True(AllowedProjectReferences.ContainsKey(project!), $"{project} has no dependency rule."));
    }

    [Theory]
    [MemberData(nameof(BackendProjects))]
    public void Project_references_follow_the_layer_rules(string project)
    {
        if (project == "PlayStationHub.Api")
        {
            return;
        }

        var references = ReadProjectReferences(project);
        var forbidden = references.Except(AllowedProjectReferences[project]).ToList();

        Assert.True(forbidden.Count == 0, $"{project} must not reference {string.Join(", ", forbidden)}.");
    }

    [Fact]
    public void Domain_uses_no_framework_or_infrastructure_assemblies()
    {
        var references = ReferencedAssemblies(typeof(Domain.Preferences.UserPreferences).Assembly);

        Assert.DoesNotContain(references, name => name.StartsWith("PlayStationHub.", StringComparison.Ordinal));
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.", StringComparison.Ordinal));
    }

    [Fact]
    public void Application_does_not_know_persistence_or_web_details()
    {
        var references = ReferencedAssemblies(typeof(Application.DependencyInjection).Assembly);

        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        Assert.DoesNotContain(references, name => name.StartsWith("PlayStationHub.Infrastructure", StringComparison.Ordinal));
        Assert.DoesNotContain(references, name => name.StartsWith("PlayStationHub.Integrations", StringComparison.Ordinal));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_the_api()
    {
        var references = ReferencedAssemblies(typeof(Infrastructure.DependencyInjection).Assembly);

        Assert.DoesNotContain("PlayStationHub.Api", references);
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Api_endpoints_do_not_touch_the_database_directly()
    {
        var apiTypes = typeof(Api.HubApplication).Assembly.GetTypes()
            .Where(type => type.Namespace?.StartsWith("PlayStationHub.Api.Endpoints", StringComparison.Ordinal) == true);

        foreach (var type in apiTypes)
        {
            var usesDbContext = type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)
                .SelectMany(method => method.GetParameters())
                .Any(parameter => parameter.ParameterType.FullName?.Contains("DbContext", StringComparison.Ordinal) == true);

            Assert.False(usesDbContext, $"{type.Name} should go through application services instead of the DbContext.");
        }
    }

    private static string[] ReferencedAssemblies(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(name => name.Name!).ToArray();

    private static string[] ReadProjectReferences(string project)
    {
        var path = Path.Combine(BackendDirectory(), project, $"{project}.csproj");
        return XDocument.Load(path)
            .Descendants("ProjectReference")
            .Select(element => Path.GetFileNameWithoutExtension(element.Attribute("Include")!.Value.Replace('\\', '/')))
            .ToArray();
    }

    private static string BackendDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PlayStationHub.slnx")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("Repository root not found."), "src", "backend");
    }
}
