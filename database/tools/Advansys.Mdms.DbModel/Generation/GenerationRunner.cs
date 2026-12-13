using System.Security.Cryptography;
using System.Text;

namespace Advansys.Mdms.DbModel.Generation;

/// <summary>Produces every generated artefact and compares it with what is on disk.</summary>
public static class GenerationRunner
{
    /// <summary>Gets all generators, in a fixed order.</summary>
    public static IReadOnlyList<DdlGenerator> Generators { get; } =
    [
        new PostgreSqlGenerator(),
        new SqlServerGenerator(),
        new OracleGenerator(partitioned: true),
        new OracleGenerator(partitioned: false),
    ];

    /// <summary>Builds the full set of files: SQL under database/generated, docs under docs/database.</summary>
    /// <returns>Paths relative to the repository root.</returns>
    public static IReadOnlyList<GeneratedFile> BuildAll(Model model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var files = new List<GeneratedFile>();
        foreach (var g in Generators)
        {
            var sql = g.Generate(model).Select(f => f with { Path = "database/generated/" + f.Path }).ToList();
            files.AddRange(sql);
            var manifest = new StringBuilder();
            foreach (var f in sql)
            {
                manifest.Append(Sha256(f.Content)).Append("  ").Append(Path.GetFileName(f.Path)).Append('\n');
            }

            files.Add(new GeneratedFile($"database/generated/{g.Folder}/SHA256SUMS", manifest.ToString()));
        }

        files.AddRange(DocsGenerator.Generate(model).Select(f => f with { Path = "docs/database/" + f.Path }));
        return files;
    }

    /// <summary>Writes the files under <paramref name="root"/>. Removes stale generated SQL files.</summary>
    public static void Write(string root, IReadOnlyList<GeneratedFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var generatedRoot = Path.Combine(root, "database", "generated");
        if (Directory.Exists(generatedRoot))
        {
            var expected = files.Select(f => Path.GetFullPath(Path.Combine(root, f.Path))).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var stale in Directory.EnumerateFiles(generatedRoot, "*", SearchOption.AllDirectories).Where(p => !expected.Contains(Path.GetFullPath(p))))
            {
                File.Delete(stale);
            }
        }

        foreach (var f in files)
        {
            var path = Path.Combine(root, f.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, f.Content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
    }

    /// <summary>Returns the files whose on-disk content differs from the generated content (or that are missing/stale).</summary>
    public static IReadOnlyList<string> Diff(string root, IReadOnlyList<GeneratedFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var diffs = new List<string>();
        foreach (var f in files)
        {
            var path = Path.Combine(root, f.Path);
            if (!File.Exists(path))
            {
                diffs.Add($"missing: {f.Path}");
            }
            else if (File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal) != f.Content)
            {
                diffs.Add($"changed: {f.Path}");
            }
        }

        var generatedRoot = Path.Combine(root, "database", "generated");
        if (Directory.Exists(generatedRoot))
        {
            var expected = files.Select(f => Path.GetFullPath(Path.Combine(root, f.Path))).ToHashSet(StringComparer.OrdinalIgnoreCase);
            diffs.AddRange(Directory.EnumerateFiles(generatedRoot, "*", SearchOption.AllDirectories)
                .Where(p => !expected.Contains(Path.GetFullPath(p)))
                .Select(p => $"stale: {Path.GetRelativePath(root, p).Replace('\\', '/')}"));
        }

        return diffs;
    }

    /// <summary>Lower-case hex SHA-256 of UTF-8 text.</summary>
    public static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
