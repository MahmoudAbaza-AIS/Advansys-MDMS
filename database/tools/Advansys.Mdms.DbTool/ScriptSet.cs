using System.Text.RegularExpressions;
using Advansys.Mdms.DbModel.Generation;

namespace Advansys.Mdms.DbTool;

/// <summary>A folder of generated scripts for one provider, verified against its SHA256SUMS manifest.</summary>
public sealed partial class ScriptSet
{
    private ScriptSet(string folder, IReadOnlyList<(string Name, string Content)> scripts, string modelVersion, string hash)
    {
        this.Folder = folder;
        this.Scripts = scripts;
        this.ModelVersion = modelVersion;
        this.Hash = hash;
    }

    /// <summary>Gets the folder the scripts were read from.</summary>
    public string Folder { get; }

    /// <summary>Gets the scripts in execution order.</summary>
    public IReadOnlyList<(string Name, string Content)> Scripts { get; }

    /// <summary>Gets the model version stated in the script headers.</summary>
    public string ModelVersion { get; }

    /// <summary>Gets the SHA-256 of the manifest, recorded in mdm.schema_version.</summary>
    public string Hash { get; }

    /// <summary>Loads and verifies a script folder. Fails if any script differs from the manifest (hand edits).</summary>
    public static ScriptSet Load(string folder)
    {
        var manifestPath = Path.Combine(folder, "SHA256SUMS");
        if (!File.Exists(manifestPath))
        {
            throw new InvalidOperationException($"No SHA256SUMS in {folder}. Run the generate command first.");
        }

        var manifest = File.ReadAllText(manifestPath).Replace("\r\n", "\n", StringComparison.Ordinal);
        var scripts = new List<(string, string)>();
        string? version = null;
        foreach (var line in manifest.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split("  ", 2);
            var content = File.ReadAllText(Path.Combine(folder, parts[1])).Replace("\r\n", "\n", StringComparison.Ordinal);
            if (GenerationRunner.Sha256(content) != parts[0])
            {
                throw new InvalidOperationException($"{parts[1]} does not match SHA256SUMS. Generated scripts must not be edited by hand; change the model and regenerate.");
            }

            var v = VersionLine().Match(content);
            if (!v.Success || (version is not null && version != v.Groups[1].Value))
            {
                throw new InvalidOperationException($"{parts[1]} has a missing or inconsistent model version header.");
            }

            version = v.Groups[1].Value;
            scripts.Add((parts[1], content));
        }

        return new ScriptSet(folder, scripts, version ?? throw new InvalidOperationException("Empty manifest."), GenerationRunner.Sha256(manifest));
    }

    [GeneratedRegex(@"^-- Model version: (\S+)$", RegexOptions.Multiline)]
    private static partial Regex VersionLine();
}
