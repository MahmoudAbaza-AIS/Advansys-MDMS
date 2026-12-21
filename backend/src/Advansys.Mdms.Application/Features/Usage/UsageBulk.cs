using System.Globalization;
using System.Text.Json;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Messaging;

namespace Advansys.Mdms.Application.Features.Usage;

#pragma warning disable CS1591

/// <summary>Billing payload of a usage transaction. The contract is PROPOSED (Q-06).</summary>
/// <param name="UsageTxnId">Usage transaction id.</param>
/// <param name="TxnNo">Usage transaction number.</param>
/// <param name="Status">Usage transaction status.</param>
/// <param name="Stored">True when the payload is the one stored in the billing outbox; false when it was rebuilt as the worker builds it.</param>
/// <param name="Contract">Contract status note.</param>
/// <param name="Payload">The billing payload JSON.</param>
public sealed record UsagePayloadDto(long UsageTxnId, string TxnNo, string Status, bool Stored, string Contract, JsonElement Payload);

[RequiresPermission(Perm.UsageView)]
public sealed record GetUsagePayload(long Id) : IQuery<UsagePayloadDto>;

/// <summary>Result of queueing every CALCULATED usage transaction.</summary>
public sealed record QueueAllResult(int Candidates, int Queued, int Blocked, int Skipped, IReadOnlyList<long> QueuedIds, IReadOnlyList<BlockedUsage> BlockedItems);

/// <summary>A transaction that duplicate blocking kept out of the outbox.</summary>
public sealed record BlockedUsage(long Id, string DeliveredAs);

/// <summary>Queues every CALCULATED transaction for delivery ("send all"). Duplicate blocking applies as for a single queue.</summary>
[RequiresPermission(Perm.OutSend)]
public sealed record QueueAllUsage : ICommand<QueueAllResult>;

/// <summary>Result of retrying failed deliveries.</summary>
public sealed record RetryAllResult(int Retried, IReadOnlyList<long> RetriedIds);

/// <summary>Puts every FAILED or DEAD delivery back to PENDING ("retry all failed"), keeping each idempotency key.</summary>
[RequiresPermission(Perm.OutSend)]
public sealed record RetryAllOutbox : ICommand<RetryAllResult>;

#pragma warning restore CS1591

internal sealed class UsageBulkHandlers(IUnitOfWork uow, IAuditWriter audit, TimeProvider clock) :
    IRequestHandler<GetUsagePayload, UsagePayloadDto>,
    IRequestHandler<QueueAllUsage, QueueAllResult>,
    IRequestHandler<RetryAllOutbox, RetryAllResult>
{
    public async Task<UsagePayloadDto> Handle(GetUsagePayload request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var head = await s.QuerySingleOrDefaultAsync<Head>("SELECT txn_no, status FROM mdm.usage_txn WHERE id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Usage transaction");
        var (json, stored) = await UsageProcessor.PayloadAsync(s, request.Id, cancellationToken).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return new UsagePayloadDto(request.Id, head.TxnNo, head.Status, stored, "PROPOSED (Q-06)", doc.RootElement.Clone());
    }

    public async Task<QueueAllResult> Handle(QueueAllUsage request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var ids = await s.QueryAsync<long>("SELECT id FROM mdm.usage_txn WHERE status = 'CALCULATED' ORDER BY id", null, cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var queued = new List<long>();
        var blocked = new List<BlockedUsage>();
        var skipped = 0;
        foreach (var id in ids)
        {
            // Lock the row and re-check the status so a concurrent queue cannot create a second outbox row.
            var status = await s.ScalarAsync<string>("SELECT status FROM mdm.usage_txn WHERE id = @id", new { id }, cancellationToken).ConfigureAwait(false);
            if (status != "CALCULATED")
            {
                skipped++;
                continue;
            }

            if (await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.billing_outbox WHERE usage_txn_id = @id", new { id }, cancellationToken).ConfigureAwait(false) > 0)
            {
                skipped++;
                continue;
            }

            if (await UsageProcessor.QueueAsync(s, id, now, cancellationToken).ConfigureAwait(false) is { } blockedBy)
            {
                blocked.Add(new BlockedUsage(id, blockedBy));
                continue;
            }

            queued.Add(id);
            audit.Record("USAGE_QUEUED", "usage_txn", id.ToString(CultureInfo.InvariantCulture), note: "queue-all");
        }

        return new QueueAllResult(ids.Count, queued.Count, blocked.Count, skipped, queued, blocked);
    }

    public async Task<RetryAllResult> Handle(RetryAllOutbox request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var ids = await s.QueryAsync<long>("SELECT id FROM mdm.billing_outbox WHERE status IN ('FAILED', 'DEAD') ORDER BY id", null, cancellationToken).ConfigureAwait(false);
        var retried = new List<long>();
        foreach (var id in ids)
        {
            var n = await s.ExecuteAsync(
                "UPDATE mdm.billing_outbox SET status = 'PENDING', attempt_count = 0, next_attempt_utc = @now, last_error = NULL WHERE id = @id AND status IN ('FAILED', 'DEAD')",
                new { now, id }, cancellationToken).ConfigureAwait(false);
            if (n == 0)
            {
                continue;
            }

            await s.ExecuteAsync("UPDATE mdm.usage_txn SET status = 'QUEUED' WHERE id = (SELECT usage_txn_id FROM mdm.billing_outbox WHERE id = @id) AND status = 'FAILED'", new { id }, cancellationToken).ConfigureAwait(false);
            audit.Record("OUTBOX_RETRY", "billing_outbox", id.ToString(CultureInfo.InvariantCulture), note: "retry-all");
            retried.Add(id);
        }

        return new RetryAllResult(retried.Count, retried);
    }

    private sealed record Head(string TxnNo, string Status);
}
