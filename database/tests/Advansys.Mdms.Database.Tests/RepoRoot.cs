namespace Advansys.Mdms.Database.Tests;

/// <summary>Locates the repository root (the folder holding Advansys.Mdms.slnx).</summary>
internal static class RepoRoot
{
    private static readonly Lazy<string> Root = new(() =>
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(System.IO.Path.Combine(dir.FullName, "Advansys.Mdms.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    });

    public static string Path => Root.Value;
}
