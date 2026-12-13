using System.Globalization;
using Advansys.Mdms.DbModel;
using Advansys.Mdms.DbModel.Generation;
using Advansys.Mdms.DbTool;

// Advansys MDMS database tool.
//   generate [--root <repo>]                 regenerate SQL, data dictionary and ERD from database/model
//   check    [--root <repo>]                 exit 1 if generated files differ from the model (CI gate)
//   init     --connection <cs> [--provider postgresql|sqlserver] [--scripts <dir>] [--from yyyy-MM-dd] [--to yyyy-MM-dd]
//            passwords from env MDMS_APP_DB_PASSWORD, MDMS_HES_DB_PASSWORD, MDMS_REPORT_DB_PASSWORD
//   verify   --connection <cs> [--provider postgresql|sqlserver]   exit 1 if any check fails
// --provider defaults to postgresql. SQL Server: the target database must exist and be empty. Oracle: not supported here.
var options = ParseOptions(args.Skip(1));
string command = args.FirstOrDefault() ?? "help";
string root = options.GetValueOrDefault("root") ?? FindRepoRoot();
string provider = (options.GetValueOrDefault("provider") ?? "postgresql").ToLowerInvariant();
if (provider is not ("postgresql" or "sqlserver"))
{
    Console.Error.WriteLine($"ERROR: --provider must be postgresql or sqlserver (got '{provider}').");
    return 2;
}

try
{
    switch (command)
    {
        case "generate":
        {
            var files = GenerationRunner.BuildAll(MdmsModel.Build());
            GenerationRunner.Write(root, files);
            Console.WriteLine($"Generated {files.Count} files under {root}");
            return 0;
        }

        case "check":
        {
            var diffs = GenerationRunner.Diff(root, GenerationRunner.BuildAll(MdmsModel.Build()));
            foreach (var d in diffs)
            {
                Console.WriteLine(d);
            }

            Console.WriteLine(diffs.Count == 0 ? "OK: generated files match the model." : $"FAIL: {diffs.Count} generated file(s) differ. Run generate and commit the result.");
            return diffs.Count == 0 ? 0 : 1;
        }

        case "init":
        {
            var cs = Required(options, "connection");
            var scripts = ScriptSet.Load(options.GetValueOrDefault("scripts") ?? Path.Combine(root, "database", "generated", provider));
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var from = options.TryGetValue("from", out var f) ? DateOnly.ParseExact(f, "yyyy-MM-dd", CultureInfo.InvariantCulture) : today.AddDays(-40);
            var to = options.TryGetValue("to", out var t) ? DateOnly.ParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture) : today.AddDays(14);
            var passwords = new LoginPasswords(
                Environment.GetEnvironmentVariable("MDMS_APP_DB_PASSWORD"),
                Environment.GetEnvironmentVariable("MDMS_HES_DB_PASSWORD"),
                Environment.GetEnvironmentVariable("MDMS_REPORT_DB_PASSWORD"));
            int created = provider == "sqlserver"
                ? await new SqlServerInstaller(cs).InstallAsync(scripts, passwords, from, to).ConfigureAwait(false)
                : await new PostgreSqlInstaller(cs).InstallAsync(scripts, passwords, from, to).ConfigureAwait(false);
            Console.WriteLine($"Installed model {scripts.ModelVersion} (scripts {scripts.Hash[..12]}), {created} {(provider == "sqlserver" ? "partition boundaries" : "partitions")} for {from:yyyy-MM-dd}..{to:yyyy-MM-dd}.");
            Console.WriteLine($"Logins created: {string.Join(", ", PostgreSqlInstaller.Logins.Where((_, i) => !string.IsNullOrEmpty(new[] { passwords.AppPassword, passwords.HesPassword, passwords.ReportPassword }[i])).Select(l => l.Login))}");
            return 0;
        }

        case "verify":
        {
            var results = provider == "sqlserver"
                ? await new SqlServerVerifier(Required(options, "connection")).VerifyAsync(MdmsModel.Build()).ConfigureAwait(false)
                : await new PostgreSqlVerifier(Required(options, "connection")).VerifyAsync(MdmsModel.Build()).ConfigureAwait(false);
            foreach (var r in results)
            {
                Console.WriteLine($"{(r.Passed ? "PASS" : "FAIL")}  {r.Name}  ({r.Detail})");
            }

            int failed = results.Count(r => !r.Passed);
            Console.WriteLine(failed == 0 ? $"PASS: {results.Count} checks" : $"FAIL: {failed} of {results.Count} checks failed");
            return failed == 0 ? 0 : 1;
        }

        default:
            Console.WriteLine("Usage: dbtool generate|check|init|verify [options]. See database/README.md.");
            return command == "help" ? 0 : 2;
    }
}
catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException)
{
    Console.Error.WriteLine("ERROR: " + ex.Message);
    return 1;
}

static Dictionary<string, string> ParseOptions(IEnumerable<string> args)
{
    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    var list = args.ToList();
    for (int i = 0; i < list.Count; i++)
    {
        if (list[i].StartsWith("--", StringComparison.Ordinal) && i + 1 < list.Count)
        {
            map[list[i][2..]] = list[++i];
        }
    }

    return map;
}

static string Required(Dictionary<string, string> options, string name)
    => options.TryGetValue(name, out var v) ? v : throw new ArgumentException($"--{name} is required.");

static string FindRepoRoot()
{
    var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Advansys.Mdms.slnx")))
    {
        dir = dir.Parent;
    }

    return dir?.FullName ?? throw new InvalidOperationException("Repository root (Advansys.Mdms.slnx) not found; pass --root.");
}
