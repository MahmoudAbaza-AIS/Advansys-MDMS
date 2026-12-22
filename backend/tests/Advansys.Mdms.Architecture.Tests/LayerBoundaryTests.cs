using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Advansys.Mdms.Architecture.Tests;

/// <summary>
/// Decision 6 and ADR-0009: Domain references nothing; Application and Api reference no database provider package or
/// provider module; the Api host holds no data-access code; provider packages are referenced only by their modules.
/// Reads the <c>*.csproj</c> and <c>*.cs</c> files of the repository, so it needs no project references.
/// </summary>
public sealed partial class LayerBoundaryTests
{
    /// <summary>NuGet packages that are database providers (ADO.NET drivers).</summary>
    private static readonly string[] ProviderPackages = ["Npgsql", "Microsoft.Data.SqlClient", "System.Data.Odbc", "Oracle."];

    /// <summary>Advansys.Data modules that wrap one provider each.</summary>
    private static readonly string[] ProviderModules = ["Advansys.Data.PostgreSql", "Advansys.Data.SqlServer", "Advansys.Data.Odbc", "Advansys.Data.Oracle"];

    private static readonly string Root = FindRoot();

    private static string Project(string relative) => Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));

    private const string Domain = "backend/src/Advansys.Mdms.Domain/Advansys.Mdms.Domain.csproj";
    private const string Application = "backend/src/Advansys.Mdms.Application/Advansys.Mdms.Application.csproj";
    private const string Api = "backend/src/Advansys.Mdms.Api/Advansys.Mdms.Api.csproj";

    [Fact]
    public void Domain_references_no_project_and_no_package()
    {
        var refs = References(Project(Domain));
        Assert.True(refs.Count == 0, "Domain must not reference anything, found: " + string.Join(", ", refs.Select(r => r.Include)));
    }

    [Theory]
    [InlineData(Application)]
    [InlineData(Api)]
    public void Application_and_Api_reference_no_provider_package_or_module(string project)
    {
        var bad = References(Project(project)).Where(r => IsProvider(r.Include)).Select(r => $"{r.Kind} {r.Include}").ToList();
        Assert.True(bad.Count == 0, $"{Path.GetFileName(project)} references a database provider: {string.Join(", ", bad)}");
    }

    [Fact]
    public void Application_project_graph_does_not_reach_a_provider_module()
    {
        // Follows ProjectReference recursively: a provider must not arrive through a shared library either.
        var reached = Closure(Project(Application)).Where(p => IsProvider(Path.GetFileNameWithoutExtension(p))).ToList();
        Assert.True(reached.Count == 0, "Application reaches a provider module through: " + string.Join(", ", reached.Select(Path.GetFileName)));
    }

    [Fact]
    public void Application_and_Domain_source_use_no_provider_namespace()
    {
        var hits = SourceFiles("backend/src/Advansys.Mdms.Application", "backend/src/Advansys.Mdms.Domain")
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, line, i)))
            .Where(x => ProviderUsing().IsMatch(x.line))
            .Select(x => $"{Relative(x.f)}:{x.i + 1}")
            .ToList();
        Assert.True(hits.Count == 0, "Provider namespaces used in Application/Domain: " + string.Join(", ", hits));
    }

    [Fact]
    public void Api_source_holds_no_data_access_code()
    {
        // ADR-0009 (b): the readiness probe and user lookups live in Infrastructure; the host maps HTTP only.
        var hits = SourceFiles("backend/src/Advansys.Mdms.Api")
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, line, i)))
            .Where(x => ApiDataAccess().IsMatch(x.line))
            .Select(x => $"{Relative(x.f)}:{x.i + 1}: {x.line.Trim()}")
            .ToList();
        Assert.True(hits.Count == 0, "Data-access code in the Api host:\n" + string.Join("\n", hits));
    }

    [Fact]
    public void Provider_packages_are_referenced_only_by_their_provider_modules_and_tests()
    {
        var offenders = new List<string>();
        foreach (var csproj in ProjectFiles())
        {
            var name = Path.GetFileNameWithoutExtension(csproj);
            if (IsProvider(name) || name.EndsWith(".Tests", StringComparison.Ordinal) || IsTool(csproj))
            {
                continue;
            }

            offenders.AddRange(References(csproj)
                .Where(r => r.Kind == "PackageReference" && ProviderPackages.Any(p => Matches(r.Include, p)))
                .Select(r => $"{Relative(csproj)} -> {r.Include}"));
        }

        Assert.True(offenders.Count == 0, "Provider packages outside their modules: " + string.Join(", ", offenders));
    }

    [Fact]
    public void The_check_sees_the_projects_it_guards()
    {
        // Guards against a moved repository making every other test vacuous.
        foreach (var p in new[] { Domain, Application, Api })
        {
            Assert.True(File.Exists(Project(p)), $"Missing {p}");
        }

        Assert.True(SourceFiles("backend/src/Advansys.Mdms.Api").Count() > 3);
        Assert.True(SourceFiles("backend/src/Advansys.Mdms.Application").Count() > 10);
        Assert.Contains(References(Project(Application)), r => r.Include.EndsWith("Advansys.Data.csproj", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Npgsql", true)]
    [InlineData("Npgsql.NodaTime", true)]
    [InlineData("Microsoft.Data.SqlClient", true)]
    [InlineData("System.Data.Odbc", true)]
    [InlineData("Oracle.ManagedDataAccess.Core", true)]
    [InlineData(@"..\..\..\shared\src\Advansys.Data.PostgreSql\Advansys.Data.PostgreSql.csproj", true)]
    [InlineData(@"..\..\..\shared\src\Advansys.Data\Advansys.Data.csproj", false)]
    [InlineData("Microsoft.Extensions.Logging.Abstractions", false)]
    [InlineData("ClosedXML", false)]
    public void Provider_detection_classifies_references(string include, bool expected) => Assert.Equal(expected, IsProvider(include));

    private static bool IsProvider(string include)
    {
        var name = Path.GetFileNameWithoutExtension(include.Replace('\\', '/').Split('/').Last());
        if (include.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
        {
            return ProviderModules.Contains(name, StringComparer.Ordinal);
        }

        return ProviderPackages.Any(p => Matches(include, p)) || ProviderModules.Contains(include, StringComparer.Ordinal);
    }

    private static bool Matches(string package, string pattern) => pattern.EndsWith('.')
        ? package.StartsWith(pattern, StringComparison.Ordinal)
        : package.Equals(pattern, StringComparison.Ordinal) || package.StartsWith(pattern + ".", StringComparison.Ordinal);

    /// <summary>Database tools (dbtool, load generator) are composition roots like the hosts.</summary>
    private static bool IsTool(string csproj) => Relative(csproj).StartsWith("database/tools/", StringComparison.Ordinal) || Relative(csproj).StartsWith("tools/", StringComparison.Ordinal);

    private static List<(string Kind, string Include)> References(string csproj) =>
        XDocument.Load(csproj).Descendants()
            .Where(e => e.Name.LocalName is "ProjectReference" or "PackageReference")
            .Select(e => (e.Name.LocalName, (string?)e.Attribute("Include") ?? string.Empty))
            .ToList();

    private static HashSet<string> Closure(string csproj)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var stack = new Stack<string>([Path.GetFullPath(csproj)]);
        while (stack.Count > 0)
        {
            var p = stack.Pop();
            foreach (var r in References(p).Where(r => r.Kind == "ProjectReference"))
            {
                var full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(p)!, r.Include.Replace('\\', Path.DirectorySeparatorChar)));
                if (seen.Add(full))
                {
                    stack.Push(full);
                }
            }
        }

        return seen;
    }

    private static IEnumerable<string> ProjectFiles() =>
        Directory.EnumerateFiles(Root, "*.csproj", SearchOption.AllDirectories).Where(NotGenerated);

    private static IEnumerable<string> SourceFiles(params string[] dirs) =>
        dirs.SelectMany(d => Directory.EnumerateFiles(Project(d), "*.cs", SearchOption.AllDirectories)).Where(NotGenerated);

    private static bool NotGenerated(string path)
    {
        var r = "/" + Relative(path) + "/";
        return !(r.Contains("/bin/", StringComparison.Ordinal) || r.Contains("/obj/", StringComparison.Ordinal) || r.Contains("/node_modules/", StringComparison.Ordinal)
            || r.StartsWith("/reference/", StringComparison.Ordinal) || r.StartsWith("/artifacts/", StringComparison.Ordinal));
    }

    private static string Relative(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Advansys.Mdms.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root (Advansys.Mdms.slnx) not found.");
    }

    [GeneratedRegex(@"^\s*using\s+(static\s+)?(Npgsql|Microsoft\.Data\.SqlClient|System\.Data\.Odbc|Oracle\.|Advansys\.Data\.(PostgreSql|SqlServer|Odbc|Oracle))")]
    private static partial Regex ProviderUsing();

    [GeneratedRegex(@"^\s*using\s+Advansys\.Data\s*;|\bAdvansys\.Data\.|\b(SqlDb|DbSession)\b|\b(Npgsql|SqlClient|Odbc)\w*")]
    private static partial Regex ApiDataAccess();
}
