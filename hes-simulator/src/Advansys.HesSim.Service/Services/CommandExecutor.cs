using System.Globalization;
using Advansys.HesSim.Data;
using Advansys.HesSim.Generation;

namespace Advansys.HesSim.Services;

/// <summary>Outcome of one command.</summary>
public sealed record CommandOutcome(long Id, string CommandRef, string Status, string ResultCode, string ResultText, string? ResultBatchRef);

/// <summary>
/// Polls <c>hes.command_request</c> for NEW commands, claims them and executes them against the simulated fleet:
/// DISCONNECT / RECONNECT change <c>hes.meter.relay_state</c>, ON_DEMAND_READ lands a register read batch, TIME_SYNC
/// touches the meter clock. Expired commands become EXPIRED, relay commands on water meters FAILED/UNSUPPORTED, and a
/// configurable share fails with COMM_FAILURE. Never talks to a real device.
/// </summary>
public sealed class CommandExecutor : BackgroundService
{
    private readonly SimContext ctx;
    private readonly ILogger<CommandExecutor> logger;

    /// <summary>Initializes a new instance of the <see cref="CommandExecutor"/> class.</summary>
    public CommandExecutor(SimContext ctx, ILogger<CommandExecutor> logger)
    {
        this.ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    private string Worker => this.ctx.Options.InstanceName;

    /// <summary>Runs one polling cycle. Public for tests.</summary>
    public async Task<IReadOnlyList<CommandOutcome>> PollOnceAsync(CancellationToken ct)
    {
        var store = this.ctx.Store;
        var now = this.ctx.UtcNow;
        int expired = await store.ExpireCommandsAsync(now, ct);
        if (expired > 0)
        {
            this.ctx.State.CommandsExpired(expired);
            this.ctx.State.Write("INFO", $"{expired} command(s) expired before execution.");
        }

        var outcomes = new List<CommandOutcome>();
        foreach (var cmd in await store.NewCommandsAsync(50, ct))
        {
            if (!await store.ClaimCommandAsync(cmd.Id, this.Worker, this.ctx.UtcNow, ct))
            {
                continue; // another executor took it
            }

            var outcome = await this.ExecuteAsync(cmd, ct);
            await store.CompleteCommandAsync(cmd.Id, outcome.Status, outcome.ResultCode, outcome.ResultText, outcome.ResultBatchRef, this.ctx.UtcNow, ct);
            this.ctx.State.CommandDone(outcome.Status);
            this.ctx.State.Write(outcome.Status == "EXECUTED" ? "INFO" : "WARN", $"Command {cmd.CommandRef} {cmd.CommandType} {cmd.MeterNo}: {outcome.Status} {outcome.ResultCode} - {outcome.ResultText}");
            outcomes.Add(outcome);
        }

        return outcomes;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!this.ctx.HasDatabase)
        {
            this.ctx.State.Write("WARN", "No database configured: command executor idle.");
            return;
        }

        try
        {
            await this.ctx.Store.ReleaseOwnClaimsAsync(this.Worker, stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warn(this.logger, ex, "Command executor", "could not release earlier claims");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await this.PollOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Failed(this.logger, ex, "Command polling");
                this.ctx.State.Write("ERROR", "Command polling failed: " + ex.Message);
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Max(1, this.ctx.State.Settings.CommandPollSeconds)), stoppingToken);
        }
    }

    private async Task<CommandOutcome> ExecuteAsync(CommandRow cmd, CancellationToken ct)
    {
        CommandOutcome Result(string status, string code, string text, string? batch = null) => new(cmd.Id, cmd.CommandRef, status, code, text, batch);
        var now = this.ctx.UtcNow;
        if (cmd.ExpiresAtUtc is { } exp && exp < now)
        {
            return Result("EXPIRED", "EXPIRED", "Expired before the head-end executed it.");
        }

        var meter = this.ctx.Fleet.Find(cmd.MeterNo);
        if (meter is null)
        {
            return Result("FAILED", "UNKNOWN_METER", $"Meter {cmd.MeterNo} is not known to the head-end.");
        }

        bool relayCommand = cmd.CommandType is "DISCONNECT" or "RECONNECT";
        if (relayCommand && !meter.IsElectricity)
        {
            return Result("FAILED", "UNSUPPORTED", $"{cmd.CommandType} is not supported by water meter {meter.MeterNo} (no supply relay).");
        }

        var rng = new DetRandom(this.ctx.Options.Fleet.Seed, DetRandom.Tag(cmd.CommandRef), DetRandom.Tag("command"));
        if (rng.Chance(this.ctx.State.Settings.CommandFailurePercent))
        {
            return Result("FAILED", "COMM_FAILURE", "Simulated communication failure: the meter did not answer.");
        }

        var store = this.ctx.Store;
        switch (cmd.CommandType)
        {
            case "DISCONNECT":
            case "RECONNECT":
            {
                string target = cmd.CommandType == "DISCONNECT" ? "DISCONNECTED" : "CONNECTED";
                string before = this.ctx.Fleet.RelayState(meter);
                await store.SetRelayAsync(meter.MeterNo, target, now, ct);
                this.ctx.Fleet.SetRelayState(meter.MeterNo, target);
                var ev = EventFactory.Create(meter.MeterNo, "RELAY_CHANGE", now, $"Relay {before} -> {target} by command {cmd.CommandRef}");
                await this.ctx.DeliverAsync([], [ev with { CorrId = cmd.CorrId ?? ev.CorrId }], "command", ct);
                return Result("EXECUTED", "OK", before == target ? $"Relay already {target}." : $"Relay {target}.");
            }

            case "ON_DEMAND_READ":
            {
                // An on-demand read returns the register at the time of the read, for the current local day.
                var date = this.ctx.Calendar.LocalDateOf(now);
                var reg = Channels.Register(meter.ServiceType);
                decimal value = this.ctx.Generator.RegisterAt(meter, now);
                string batchRef = "OD-" + cmd.CommandRef;
                var msg = new LandingMessage
                {
                    BatchRef = batchRef.Length > 64 ? batchRef[..64] : batchRef,
                    MeterNo = meter.MeterNo,
                    ReadDate = date,
                    SentAtUtc = now,
                    Intervals = [],
                    Registers = [new RegisterValue(reg.Code, reg.Uom, now, value)],
                };
                await this.ctx.DeliverAsync([msg], [], "command", ct);
                await store.TouchMeterAsync(meter.MeterNo, now, ct);
                return Result("EXECUTED", "OK", string.Create(CultureInfo.InvariantCulture, $"{reg.Code} = {value:F3} {reg.Uom} at {now:yyyy-MM-ddTHH:mm:ss}Z."), msg.BatchRef);
            }

            case "TIME_SYNC":
            {
                int drift = rng.Next(-90, 91);
                await store.TouchMeterAsync(meter.MeterNo, now, ct);
                await this.ctx.DeliverAsync([], [EventFactory.Create(meter.MeterNo, "CLOCK_SYNC", now, string.Create(CultureInfo.InvariantCulture, $"Clock corrected by {drift} s"))], "command", ct);
                return Result("EXECUTED", "OK", string.Create(CultureInfo.InvariantCulture, $"Clock synchronised; drift was {drift} s."));
            }

            default:
                return Result("FAILED", "UNSUPPORTED", $"Command type {cmd.CommandType} is not supported.");
        }
    }
}
