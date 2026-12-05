using System.Reflection;
using System.Xml.Linq;
using Core.Domain;

namespace Core.Tests;

public sealed class ArchitectureTests
{
    private static readonly string[] ForbiddenPrefixes =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Microsoft.Data.Sqlite",
        "Scalar.AspNetCore",
        "Infrastructure",
        "Api",
        "Web",
        "Cli"
    ];

    private static readonly Assembly CoreAssembly = typeof(Book).Assembly;

    [Fact]
    public void Core_DoesNotReferenceInfrastructureOrWebAssemblies()
    {
        var offending = CoreAssembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "")
            .Where(name => ForbiddenPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(offending);
    }

    [Fact]
    public void Core_PublicTypesDoNotExposeForbiddenTypes()
    {
        var offending = CoreAssembly.GetExportedTypes()
            .SelectMany(t => t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .SelectMany(MemberTypes)
                .Select(m => (Type: t.FullName, Used: m.Namespace ?? "")))
            .Where(x => ForbiddenPrefixes.Any(p => x.Used.StartsWith(p, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(offending);
    }

    [Fact]
    public void CoreProject_HasNoPackageOrProjectReferences()
    {
        var csproj = Path.Combine(SolutionRoot(), "src", "Core", "Core.csproj");
        var project = XDocument.Load(csproj);

        Assert.Empty(project.Descendants("PackageReference"));
        Assert.Empty(project.Descendants("ProjectReference"));
    }

    private static IEnumerable<Type> MemberTypes(MemberInfo member) => member switch
    {
        PropertyInfo p => [p.PropertyType],
        FieldInfo f => [f.FieldType],
        MethodInfo m => m.GetParameters().Select(x => x.ParameterType).Append(m.ReturnType),
        ConstructorInfo c => c.GetParameters().Select(x => x.ParameterType),
        _ => []
    };

    private static string SolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CrossApp.sln")))
            dir = dir.Parent;

        return dir?.FullName ?? throw new DirectoryNotFoundException("Не знайдено CrossApp.sln");
    }
}
