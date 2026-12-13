using Advansys.Data;
using System.Globalization;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Messaging;

namespace Advansys.Mdms.Application.Features.Operations;

#pragma warning disable CS1591

public sealed record EventDto(long Id, string MeterNo, string EventRef, string EventCode, string Severity, DateTime OccurredAtUtc, DateTime ReceivedAtUtc, string? Details, string Status, string? AcknowledgedBy, DateTime? AcknowledgedAtUtc, string? AckNote, string? CorrId);

[RequiresPermission(Perm.EventView)]
public sealed record ListEvents : PageQuery, IQuery<Paged<EventDto>>
{
    public string? MeterNo { get; init; }

    public string? Severity { get; init; }

    public string? Status { get; init; }

    public string? EventCode { get; init; }

    public DateTime? FromUtc { get; init; }

    public DateTime? ToUtc { get; init; }
}

[RequiresPermission(Perm.EventView)]
public sealed record GetEvent(long Id) : IQuery<EventDto>;

[RequiresPermission(Perm.EventAck)]
public sealed record AcknowledgeEvents(IReadOnlyList<long> Ids, string? Note) : ICommand<int>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (this.Ids is null || this.Ids.Count == 0) { yield return new("ids", "required", "Select at least one event."); }
    }
}

public sealed record CommandDto(long Id, string CommandNo, string MeterNo, string CommandType, string Reason, string Status, bool RequiresApproval, string RequestedBy, DateTime RequestedAtUtc, string? ApprovedBy, DateTime? ApprovedAtUtc, string? RejectedReason, DateTime? DispatchedAtUtc, DateTime? CompletedAtUtc, string? ResultCode, string? ResultText, DateTime ExpiresAtUtc, string? CorrId, int RowVersion);

[RequiresPermission(Perm.CmdView)]
public sealed record ListCommands : PageQuery, IQuery<Paged<CommandDto>>
{
    public string? Status { get; init; }

    public string? MeterNo { get; init; }
}

/// <summary>Requests a SIMULATED remote command. Disconnect/reconnect need approval by a different user.</summary>
[RequiresPermission(Perm.CmdRequest)]
public sealed record RequestCommand(string MeterNo, string CommandType, string Reason) : ICommand<CommandDto>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (this.CommandType is not ("ON_DEMAND_READ" or "DISCONNECT" or "RECONNECT" or "TIME_SYNC")) { yield return new("commandType", "invalid", "Unknown command type."); }
        if (string.IsNullOrWhiteSpace(this.Reason) || this.Reason.Length > 500) { yield return new("reason", "required", "A reason is required (max 500)."); }
        if (string.IsNullOrWhiteSpace(this.MeterNo)) { yield return new("meterNo", "required", "Meter is required."); }
    }
}

[RequiresPermission(Perm.CmdApprove)]
public sealed record ApproveCommand(long Id, int RowVersion) : ICommand<CommandDto>;

[RequiresPermission(Perm.CmdApprove)]
public sealed record RejectCommand(long Id, int RowVersion, string Reason) : ICommand<CommandDto>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Reason)) { yield return new("reason", "required", "A reason is required."); }
    }
}

[RequiresPermission(Perm.CmdRequest)]
public sealed record CancelCommand(long Id, int RowVersion) : ICommand<CommandDto>;

#pragma warning restore CS1591

internal sealed class EventCommandHandlers(IUnitOfWork uow, ICurrentUser me, IAuditWriter audit, ISettings settings, TimeProvider clock) :
    IRequestHandler<ListEvents, Paged<EventDto>>,
    IRequestHandler<GetEvent, EventDto>,
    IRequestHandler<AcknowledgeEvents, int>,
    IRequestHandler<ListCommands, Paged<CommandDto>>,
    IRequestHandler<RequestCommand, CommandDto>,
    IRequestHandler<ApproveCommand, CommandDto>,
    IRequestHandler<RejectCommand, CommandDto>,
    IRequestHandler<CancelCommand, CommandDto>
{
    private const string EventCols = "id, meter_no, event_ref, event_code, severity, occurred_at_utc, received_at_utc, details, status, acknowledged_by, acknowledged_at_utc, ack_note, corr_id";
    private const string CmdCols = "id, command_no, meter_no, command_type, reason, status, requires_approval, requested_by, requested_at_utc, approved_by, approved_at_utc, rejected_reason, dispatched_at_utc, completed_at_utc, result_code, result_text, expires_at_utc, corr_id, row_version";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Paged<EventDto>> Handle(ListEvents request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var args = new Dictionary<string, object?> { ["m"] = TypedNull.Of(request.MeterNo), ["sev"] = TypedNull.Of(request.Severity), ["st"] = TypedNull.Of(request.Status), ["c"] = TypedNull.Of(request.EventCode), ["f"] = TypedNull.Of(request.FromUtc), ["t"] = TypedNull.Of(request.ToUtc), ["q"] = TypedNull.Of(request.Like) };
        return await Sql.PageAsync<EventDto>(
            s, EventCols,
            "FROM mdm.device_event WHERE (@m IS NULL OR meter_no = @m) AND (@sev IS NULL OR severity = @sev) AND (@st IS NULL OR status = @st) AND (@c IS NULL OR event_code = @c) AND (@f IS NULL OR occurred_at_utc >= @f) AND (@t IS NULL OR occurred_at_utc < @t) AND (@q IS NULL OR LOWER(meter_no) LIKE @q)",
            "occurred_at_utc DESC, id DESC", args, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<EventDto> Handle(GetEvent request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QuerySingleOrDefaultAsync<EventDto>($"SELECT {EventCols} FROM mdm.device_event WHERE id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Event");
    }

    public async Task<int> Handle(AcknowledgeEvents request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var n = 0;
        foreach (var id in request.Ids.Distinct())
        {
            var changed = await s.ExecuteAsync(
                "UPDATE mdm.device_event SET status = 'ACKNOWLEDGED', acknowledged_by = @by, acknowledged_at_utc = @now, ack_note = @note, row_version = row_version + 1 WHERE id = @id AND status = 'NEW'",
                new { by = me.Username, now = this.Now, note = request.Note, id }, cancellationToken).ConfigureAwait(false);
            if (changed > 0)
            {
                audit.Record("EVENT_ACKNOWLEDGED", "device_event", id.ToString(CultureInfo.InvariantCulture), new { status = "NEW" }, new { status = "ACKNOWLEDGED", request.Note });
                n++;
            }
        }

        return n;
    }

    public async Task<Paged<CommandDto>> Handle(ListCommands request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var args = new Dictionary<string, object?> { ["st"] = TypedNull.Of(request.Status), ["m"] = TypedNull.Of(request.MeterNo), ["q"] = TypedNull.Of(request.Like) };
        return await Sql.PageAsync<CommandDto>(
            s, CmdCols, "FROM mdm.remote_command WHERE (@st IS NULL OR status = @st) AND (@m IS NULL OR meter_no = @m) AND (@q IS NULL OR LOWER(command_no) LIKE @q OR LOWER(meter_no) LIKE @q)",
            "requested_at_utc DESC, id DESC", args, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CommandDto> Handle(RequestCommand request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var device = await s.QuerySingleOrDefaultAsync<DevRow>("SELECT id, meter_no, status FROM mdm.device WHERE meter_no = @m", new { m = request.MeterNo.Trim() }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.Invalid("meterNo", "Unknown meter.");
        var needsApproval = request.CommandType is "DISCONNECT" or "RECONNECT";
        var minutes = await settings.GetIntAsync("command.expiry_minutes", 60, cancellationToken).ConfigureAwait(false);
        var id = await s.InsertReturningIdAsync(
            "INSERT INTO mdm.remote_command (command_no, device_id, meter_no, command_type, reason, status, requires_approval, requested_by_user_id, requested_by, requested_at_utc, expires_at_utc, corr_id) " +
            "VALUES (@no, @d, @m, @t, @r, @st, @ra, @uid, @u, @now, @exp, @corr)",
            "id",
            new { no = Numbers.New("CMD", this.Now), d = device.Id, m = device.MeterNo, t = request.CommandType, r = request.Reason, st = needsApproval ? "PENDING_APPROVAL" : "APPROVED", ra = needsApproval, uid = me.UserId, u = me.Username, now = this.Now, exp = this.Now.AddMinutes(minutes), corr = me.CorrelationId },
            cancellationToken).ConfigureAwait(false);
        var dto = await this.GetAsync(id, cancellationToken).ConfigureAwait(false);
        audit.Record("COMMAND_REQUESTED", "remote_command", id.ToString(CultureInfo.InvariantCulture), after: dto);
        return dto;
    }

    public async Task<CommandDto> Handle(ApproveCommand request, CancellationToken cancellationToken)
    {
        var c = await this.GetAsync(request.Id, cancellationToken).ConfigureAwait(false);
        Check(c, request.RowVersion, "PENDING_APPROVAL");
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var requesterId = await s.ScalarAsync<long>("SELECT requested_by_user_id FROM mdm.remote_command WHERE id = @id", new { id = c.Id }, cancellationToken).ConfigureAwait(false);
        if (me.UserId is null || me.UserId == requesterId)
        {
            throw AppException.Conflict("four_eyes", "A command must be approved by a different user than the requester.");
        }

        if (c.ExpiresAtUtc <= this.Now)
        {
            throw AppException.Conflict("expired", "The command has expired.");
        }

        await s.ExecuteAsync(
            "UPDATE mdm.remote_command SET status = 'APPROVED', approved_by_user_id = @uid, approved_by = @u, approved_at_utc = @now, row_version = row_version + 1 WHERE id = @id AND row_version = @rv",
            new { uid = me.UserId, u = me.Username, now = this.Now, id = c.Id, rv = c.RowVersion }, cancellationToken).ConfigureAwait(false);
        var dto = await this.GetAsync(c.Id, cancellationToken).ConfigureAwait(false);
        audit.Record("COMMAND_APPROVED", "remote_command", c.Id.ToString(CultureInfo.InvariantCulture), new { c.Status }, new { dto.Status, dto.ApprovedBy });
        return dto;
    }

    public async Task<CommandDto> Handle(RejectCommand request, CancellationToken cancellationToken)
    {
        var c = await this.GetAsync(request.Id, cancellationToken).ConfigureAwait(false);
        Check(c, request.RowVersion, "PENDING_APPROVAL");
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync(
            "UPDATE mdm.remote_command SET status = 'REJECTED', rejected_reason = @r, completed_at_utc = @now, row_version = row_version + 1 WHERE id = @id AND row_version = @rv",
            new { r = request.Reason, now = this.Now, id = c.Id, rv = c.RowVersion }, cancellationToken).ConfigureAwait(false);
        audit.Record("COMMAND_REJECTED", "remote_command", c.Id.ToString(CultureInfo.InvariantCulture), new { c.Status }, new { status = "REJECTED", request.Reason });
        return await this.GetAsync(c.Id, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CommandDto> Handle(CancelCommand request, CancellationToken cancellationToken)
    {
        var c = await this.GetAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (c.Status is not ("PENDING_APPROVAL" or "APPROVED"))
        {
            throw AppException.Conflict("invalid_transition", $"A {c.Status} command cannot be cancelled.");
        }

        Check(c, request.RowVersion, c.Status);
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync("UPDATE mdm.remote_command SET status = 'CANCELLED', completed_at_utc = @now, row_version = row_version + 1 WHERE id = @id AND row_version = @rv", new { now = this.Now, id = c.Id, rv = c.RowVersion }, cancellationToken).ConfigureAwait(false);
        audit.Record("COMMAND_CANCELLED", "remote_command", c.Id.ToString(CultureInfo.InvariantCulture), new { c.Status }, new { status = "CANCELLED" });
        return await this.GetAsync(c.Id, cancellationToken).ConfigureAwait(false);
    }

    private static void Check(CommandDto c, int rowVersion, string expected)
    {
        if (c.RowVersion != rowVersion)
        {
            throw AppException.Concurrency();
        }

        if (c.Status != expected)
        {
            throw AppException.Conflict("invalid_transition", $"The command is {c.Status}.");
        }
    }

    private async Task<CommandDto> GetAsync(long id, CancellationToken ct)
    {
        var s = await uow.SessionAsync(ct).ConfigureAwait(false);
        return await s.QuerySingleOrDefaultAsync<CommandDto>($"SELECT {CmdCols} FROM mdm.remote_command WHERE id = @id", new { id }, ct).ConfigureAwait(false)
            ?? throw AppException.NotFound("Command");
    }

    private sealed record DevRow(long Id, string MeterNo, string Status);
}
