using System.Diagnostics;
using System.Text.Json;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Domain.Audit;

namespace Advansys.Mdms.Infrastructure.Audit;

/// <summary>
/// The hash chain of this process. One chain per process start, so parallel processes never fork a chain.
/// Appends are serialised: the lock is held from flush until the transaction ends, so a rolled-back
/// transaction never leaves a gap or a dangling previous hash.
/// </summary>
public sealed class AuditChain : IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <summary>Initializes a new instance of the <see cref="AuditChain"/> class.</summary>
    public AuditChain(string processName)
    {
        this.ChainId = $"{processName}-{Environment.MachineName}-{Environment.ProcessId}-{Guid.NewGuid():N}"[..40];
    }

    /// <summary>Gets the chain id.</summary>
    public string ChainId { get; }

    /// <summary>Gets the sequence of the last committed row.</summary>
    public long Seq { get; private set; }

    /// <summary>Gets the hash of the last committed row.</summary>
    public string? LastHash { get; private set; }

    internal Task EnterAsync(CancellationToken ct) => this.gate.WaitAsync(ct);

    internal void Commit(long seq, string? hash)
    {
        this.Seq = seq;
        this.LastHash = hash;
    }

    internal void Exit() => this.gate.Release();

    /// <inheritdoc/>
    public void Dispose() => this.gate.Dispose();
}

/// <summary>Scoped audit writer: buffers entries and writes them hash-chained in the command's transaction.</summary>
public sealed class AuditWriter(IUnitOfWork unitOfWork, ICurrentUser user, AuditChain chain, TimeProvider clock) : IAuditWriter
{
    private readonly List<Entry> pending = [];
    private bool holding;
    private long newSeq;
    private string? newHash;

    /// <inheritdoc/>
    public void Record(string action, string entityType, string? entityId, object? before = null, object? after = null, string? note = null)
        => this.pending.Add(new Entry(action, entityType, entityId, Serialize(before), Serialize(after), note));

    /// <inheritdoc/>
    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        if (this.pending.Count == 0)
        {
            return;
        }

        await chain.EnterAsync(cancellationToken).ConfigureAwait(false);
        this.holding = true;
        var s = await unitOfWork.SessionAsync(cancellationToken).ConfigureAwait(false);
        var seq = chain.Seq;
        var prev = chain.LastHash;
        var roles = string.Join(",", user.Roles);
        foreach (var e in this.pending)
        {
            seq++;
            var at = clock.GetUtcNow().UtcDateTime;
            at = new DateTime(at.Ticks - (at.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
            var content = new AuditContent(chain.ChainId, seq, at, user.Username, e.Action, e.EntityType, e.EntityId, CanonicalJson.From(e.Before), CanonicalJson.From(e.After), e.Note, user.CorrelationId, prev);
            var hash = AuditHash.Compute(content);
            await s.ExecuteAsync(
                """
                INSERT INTO mdm.audit_log (occurred_at_utc, user_id, username, role_codes, action, entity_type, entity_id, before_data, after_data, note, client_ip, corr_id, chain_id, chain_seq, prev_hash, row_hash)
                VALUES (@at, @uid, @user, @roles, @action, @etype, @eid, @before, @after, @note, @ip, @corr, @chain, @seq, @prev, @hash)
                """,
                new
                {
                    at,
                    uid = user.UserId,
                    user = user.Username,
                    roles = roles.Length == 0 ? null : roles[..Math.Min(200, roles.Length)],
                    action = e.Action,
                    etype = e.EntityType,
                    eid = e.EntityId,
                    before = e.Before is null ? null : new Advansys.Data.SqlJson(e.Before),
                    after = e.After is null ? null : new Advansys.Data.SqlJson(e.After),
                    note = e.Note,
                    ip = user.ClientIp,
                    corr = user.CorrelationId,
                    chain = chain.ChainId,
                    seq,
                    prev,
                    hash,
                },
                cancellationToken).ConfigureAwait(false);
            prev = hash;
        }

        this.newSeq = seq;
        this.newHash = prev;
        this.pending.Clear();
    }

    /// <inheritdoc/>
    public void Committed()
    {
        if (this.holding)
        {
            chain.Commit(this.newSeq, this.newHash);
            this.holding = false;
            chain.Exit();
        }
    }

    /// <inheritdoc/>
    public void RolledBack()
    {
        this.pending.Clear();
        if (this.holding)
        {
            this.holding = false;
            chain.Exit();
        }
    }

    private static string? Serialize(object? value) => value switch
    {
        null => null,
        string s => JsonSerializer.Serialize(new { value = s }, Sql.JsonOptions),
        _ => JsonSerializer.Serialize(value, Sql.JsonOptions),
    };

    [DebuggerDisplay("{Action} {EntityType} {EntityId}")]
    private sealed record Entry(string Action, string EntityType, string? EntityId, string? Before, string? After, string? Note);
}
