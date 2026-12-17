using Advansys.Data;
using System.Globalization;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Messaging;

namespace Advansys.Mdms.Application.Features.Usage;

#pragma warning disable CS1591

/// <summary>Requests usage calculation. The API only records the request; the worker calculates (MDMS-08).</summary>
[RequiresPermission(Perm.UsageRun)]
public sealed record RequestUsage(string? SpNo, string? ServiceType, DateOnly PeriodStart, DateOnly PeriodEnd, bool AutoQueue = true) : ICommand<UsageRequestDto>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (this.PeriodEnd < this.PeriodStart) { yield return new("periodEnd", "invalid", "Period end must not be before the start."); }
        if (this.PeriodEnd.DayNumber - this.PeriodStart.DayNumber > 92) { yield return new("periodEnd", "invalid", "At most 93 days per request."); }
        if (this.ServiceType is not (null or "E" or "W")) { yield return new("serviceType", "invalid", "Service type must be E or W."); }
    }
}

public sealed record UsageRequestDto(long Id, string RequestNo, string? SpNo, string? ServiceType, DateOnly PeriodStart, DateOnly PeriodEnd, bool AutoQueue, string Status, string RequestedBy, DateTime RequestedAtUtc, DateTime? FinishedAtUtc, int TxnCount, int HeldCount, string? ErrorText);

[RequiresPermission(Perm.UsageView)]
public sealed record ListUsageRequests : PageQuery, IQuery<Paged<UsageRequestDto>>;

[RequiresPermission(Perm.UsageView)]
public sealed record GetUsageRequest(long Id) : IQuery<UsageRequestDto>;

public sealed record UsageTxnDto(long Id, string TxnNo, string SpNo, string? AccountNo, string ServiceType, DateOnly PeriodStart, DateOnly PeriodEnd, string Status, string IdempotencyKey, short VersionNo, int EstimatedCount, int EditedCount, int MissingCount, int IssueCount, DateTime CalculatedAtUtc, string CalculatedBy);

[RequiresPermission(Perm.UsageView)]
public sealed record ListUsage : PageQuery, IQuery<Paged<UsageTxnDto>>
{
    public string? Status { get; init; }

    public string? SpNo { get; init; }
}

public sealed record DeterminantDto(string DeterminantCode, string? UomCode, decimal? Quantity, string? TouPeriodCode);

public sealed record UsageIssueDto(DateOnly? IssueDate, string IssueCode, string Message);

public sealed record UsageDeviceDto(string MeterNo, DateOnly FromDate, DateOnly ToDate);

public sealed record OutboxDto(long Id, long UsageTxnId, string IdempotencyKey, string Status, short AttemptCount, DateTime? NextAttemptUtc, string? LastError, string? AckRef, DateTime CreatedAtUtc, DateTime? SentAtUtc, DateTime? AckedAtUtc, string? CorrId);

public sealed record UsageDetail(UsageTxnDto Txn, IReadOnlyList<DeterminantDto> Determinants, IReadOnlyList<UsageIssueDto> Issues, IReadOnlyList<UsageDeviceDto> Devices, IReadOnlyList<OutboxDto> Deliveries);

[RequiresPermission(Perm.UsageView)]
public sealed record GetUsage(long Id) : IQuery<UsageDetail>;

/// <summary>Queues a CALCULATED transaction for delivery (when the request did not auto-queue).</summary>
[RequiresPermission(Perm.OutSend)]
public sealed record QueueUsage(long Id) : ICommand<bool>;

[RequiresPermission(Perm.UsageView)]
public sealed record ListOutbox : PageQuery, IQuery<Paged<OutboxDto>>
{
    public string? Status { get; init; }
}

/// <summary>Puts a FAILED/DEAD delivery back to PENDING (same idempotency key, so billing applies it at most once).</summary>
[RequiresPermission(Perm.OutSend)]
public sealed record RetryOutbox(long Id) : ICommand<bool>;

#pragma warning restore CS1591

internal sealed class UsageHandlers(IUnitOfWork uow, ICurrentUser me, IAuditWriter audit, TimeProvider clock) :
    IRequestHandler<RequestUsage, UsageRequestDto>,
    IRequestHandler<ListUsageRequests, Paged<UsageRequestDto>>,
    IRequestHandler<GetUsageRequest, UsageRequestDto>,
    IRequestHandler<ListUsage, Paged<UsageTxnDto>>,
    IRequestHandler<GetUsage, UsageDetail>,
    IRequestHandler<QueueUsage, bool>,
    IRequestHandler<ListOutbox, Paged<OutboxDto>>,
    IRequestHandler<RetryOutbox, bool>
{
    private const string ReqSelect = "r.id, r.request_no, sp.sp_no, r.service_type, r.period_start, r.period_end, r.auto_queue, r.status, r.requested_by, r.requested_at_utc, r.finished_at_utc, r.txn_count, r.held_count, r.error_text";
    private const string ReqFrom = "FROM mdm.usage_request r LEFT JOIN mdm.service_point sp ON sp.id = r.service_point_id";
    private const string TxnSelect = "u.id, u.txn_no, sp.sp_no, a.account_no, u.service_type, u.period_start, u.period_end, u.status, u.idempotency_key, u.version_no, u.estimated_count, u.edited_count, u.missing_count, u.issue_count, u.calculated_at_utc, u.calculated_by";
    private const string TxnFrom = "FROM mdm.usage_txn u JOIN mdm.service_point sp ON sp.id = u.service_point_id LEFT JOIN mdm.account a ON a.id = u.account_id";
    private const string OutCols = "id, usage_txn_id, idempotency_key, status, attempt_count, next_attempt_utc, last_error, ack_ref, created_at_utc, sent_at_utc, acked_at_utc, corr_id";

    public async Task<UsageRequestDto> Handle(RequestUsage request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        long? spId = null;
        if (!string.IsNullOrWhiteSpace(request.SpNo))
        {
            spId = await s.ScalarAsync<long?>("SELECT id FROM mdm.service_point WHERE sp_no = @sp", new { sp = request.SpNo.Trim() }, cancellationToken).ConfigureAwait(false)
                ?? throw AppException.Invalid("spNo", "Unknown service point.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var id = await s.InsertReturningIdAsync(
            "INSERT INTO mdm.usage_request (request_no, service_point_id, service_type, period_start, period_end, auto_queue, status, requested_by, requested_at_utc, corr_id) VALUES (@no, @sp, @st, @ps, @pe, @aq, 'NEW', @by, @now, @corr)",
            "id",
            new { no = Numbers.New("UR", now), sp = spId, st = request.ServiceType, ps = request.PeriodStart, pe = request.PeriodEnd, aq = request.AutoQueue, by = me.Username, now, corr = me.CorrelationId },
            cancellationToken).ConfigureAwait(false);
        audit.Record("USAGE_REQUESTED", "usage_request", id.ToString(CultureInfo.InvariantCulture), after: request);
        return await this.Handle(new GetUsageRequest(id), cancellationToken).ConfigureAwait(false);
    }

    public async Task<Paged<UsageRequestDto>> Handle(ListUsageRequests request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await Sql.PageAsync<UsageRequestDto>(s, ReqSelect, ReqFrom + " WHERE (@q IS NULL OR LOWER(r.request_no) LIKE @q)", "r.requested_at_utc DESC, r.id DESC", new Dictionary<string, object?> { ["q"] = TypedNull.Of(request.Like) }, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<UsageRequestDto> Handle(GetUsageRequest request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QuerySingleOrDefaultAsync<UsageRequestDto>($"SELECT {ReqSelect} {ReqFrom} WHERE r.id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Usage request");
    }

    public async Task<Paged<UsageTxnDto>> Handle(ListUsage request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var args = new Dictionary<string, object?> { ["st"] = TypedNull.Of(request.Status), ["sp"] = TypedNull.Of(request.SpNo), ["q"] = TypedNull.Of(request.Like) };
        return await Sql.PageAsync<UsageTxnDto>(s, TxnSelect, TxnFrom + " WHERE (@st IS NULL OR u.status = @st) AND (@sp IS NULL OR sp.sp_no = @sp) AND (@q IS NULL OR LOWER(u.txn_no) LIKE @q OR LOWER(sp.sp_no) LIKE @q)", "u.calculated_at_utc DESC, u.id DESC", args, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<UsageDetail> Handle(GetUsage request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var t = await s.QuerySingleOrDefaultAsync<UsageTxnDto>($"SELECT {TxnSelect} {TxnFrom} WHERE u.id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Usage transaction");
        return new UsageDetail(
            t,
            await s.QueryAsync<DeterminantDto>("SELECT determinant_code, uom_code, quantity, tou_period_code FROM mdm.usage_determinant WHERE usage_txn_id = @id ORDER BY sort_no", new { id = t.Id }, cancellationToken).ConfigureAwait(false),
            await s.QueryAsync<UsageIssueDto>("SELECT issue_date, issue_code, message FROM mdm.usage_issue WHERE usage_txn_id = @id ORDER BY issue_date", new { id = t.Id }, cancellationToken).ConfigureAwait(false),
            await s.QueryAsync<UsageDeviceDto>("SELECT d.meter_no, x.from_date, x.to_date FROM mdm.usage_txn_device x JOIN mdm.device d ON d.id = x.device_id WHERE x.usage_txn_id = @id ORDER BY x.from_date", new { id = t.Id }, cancellationToken).ConfigureAwait(false),
            await s.QueryAsync<OutboxDto>($"SELECT {OutCols} FROM mdm.billing_outbox WHERE usage_txn_id = @id ORDER BY id", new { id = t.Id }, cancellationToken).ConfigureAwait(false));
    }

    public async Task<bool> Handle(QueueUsage request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        if (await UsageProcessor.QueueAsync(s, request.Id, clock.GetUtcNow().UtcDateTime, cancellationToken).ConfigureAwait(false) is { } blockedBy)
        {
            throw AppException.Conflict("duplicate_blocked", $"Same period already delivered as {blockedBy}; set billing.redeliver_corrections to true to send corrections.");
        }

        audit.Record("USAGE_QUEUED", "usage_txn", request.Id.ToString(CultureInfo.InvariantCulture));
        return true;
    }

    public async Task<Paged<OutboxDto>> Handle(ListOutbox request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await Sql.PageAsync<OutboxDto>(s, OutCols, "FROM mdm.billing_outbox WHERE (@st IS NULL OR status = @st) AND (@q IS NULL OR LOWER(idempotency_key) LIKE @q)", "created_at_utc DESC, id DESC", new Dictionary<string, object?> { ["st"] = TypedNull.Of(request.Status), ["q"] = TypedNull.Of(request.Like) }, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> Handle(RetryOutbox request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var n = await s.ExecuteAsync("UPDATE mdm.billing_outbox SET status = 'PENDING', attempt_count = 0, next_attempt_utc = @now, last_error = NULL WHERE id = @id AND status IN ('FAILED', 'DEAD')", new { now, id = request.Id }, cancellationToken).ConfigureAwait(false);
        if (n == 0)
        {
            throw AppException.Conflict("not_retryable", "Only FAILED or DEAD deliveries can be retried.");
        }

        await s.ExecuteAsync("UPDATE mdm.usage_txn SET status = 'QUEUED' WHERE id = (SELECT usage_txn_id FROM mdm.billing_outbox WHERE id = @id) AND status = 'FAILED'", new { id = request.Id }, cancellationToken).ConfigureAwait(false);
        audit.Record("OUTBOX_RETRY", "billing_outbox", request.Id.ToString(CultureInfo.InvariantCulture));
        return true;
    }
}
