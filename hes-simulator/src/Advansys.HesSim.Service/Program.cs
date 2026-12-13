// Advansys HES simulator: web service + control page, or a CLI command (see hes-simulator/README.md).
// Writes only the hes landing schema, through a login in role hes_writer. Never talks to real devices.
using Advansys.HesSim;
using Advansys.HesSim.Cli;

try
{
    if (args.Length > 0 && SimCli.Commands.Contains(args[0]))
    {
        return await SimCli.RunAsync(args, Console.Out);
    }

    await using var app = SimHost.Build(args);
    await app.RunAsync();
    return 0;
}
catch (ProductionRefusedException ex)
{
    await Console.Error.WriteLineAsync("REFUSED: " + ex.Message);
    return 3;
}
catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException or IOException)
{
    await Console.Error.WriteLineAsync("ERROR: " + ex.Message);
    return 1;
}
