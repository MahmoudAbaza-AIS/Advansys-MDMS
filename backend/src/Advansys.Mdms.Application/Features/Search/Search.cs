using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Messaging;

namespace Advansys.Mdms.Application.Features.Search;

#pragma warning disable CS1591

/// <summary>
/// 360° search (prototype global search): meters, service points, accounts, exceptions, IMD (message or correlation ID),
/// usage transactions and interface messages. Each category is returned only when the user may view it; customer names
/// are matched and shown only with <c>pii.view</c>.
/// </summary>
public sealed record GlobalSearch(string Q, int Limit = 8) : IQuery<SearchResultDto>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Q) || this.Q.Trim().Length < 2 || this.Q.Length > 64)
        {
            yield return new("q", "invalid", "Search text must be 2 to 64 characters.");
        }

        if (this.Limit is < 1 or > 50)
        {
            yield return new("limit", "invalid", "Limit must be between 1 and 50.");
        }
    }
}

/// <summary>One search hit. <c>Key</c> is what the UI opens (for IMD: "id|yyyy-MM-dd").</summary>
public sealed record SearchHit(string Kind, long Id, string Key, string Title, string? Detail, string? Status, DateOnly? Date);

public sealed record SearchResultDto(
    string Query,
    IReadOnlyList<SearchHit> Meters,
    IReadOnlyList<SearchHit> ServicePoints,
    IReadOnlyList<SearchHit> Accounts,
    IReadOnlyList<SearchHit> Exceptions,
    IReadOnlyList<SearchHit> Imd,
    IReadOnlyList<SearchHit> Usage,
    IReadOnlyList<SearchHit> Messages);

#pragma warning restore CS1591

internal sealed class SearchHandler(IUnitOfWork uow, ICurrentUser user, TimeProvider clock) : IRequestHandler<GlobalSearch, SearchResultDto>
{
    public async Task<SearchResultDto> Handle(GlobalSearch request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var term = request.Q.Trim();
        var like = "%" + term.ToLowerInvariant().Replace("%", string.Empty, StringComparison.Ordinal).Replace("_", string.Empty, StringComparison.Ordinal) + "%";
        var n = request.Limit;
        var pii = user.Has(Perm.PiiView);
        var since = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-62);
        IReadOnlyList<SearchHit> none = [];

        async Task<IReadOnlyList<SearchHit>> Run(string kind, string sql, string order, Func<HitRow, string> key)
        {
            var rows = await s.QueryAsync<HitRow>(s.Dialect.Page(sql + " ORDER BY " + order, "o", "n"), new { q = like, since, o = 0, n }, cancellationToken).ConfigureAwait(false);
            return rows.Select(r => new SearchHit(kind, r.Id, key(r), r.Title, Join(r.D1, r.D2, r.D3), r.Status, r.ReadDate)).ToList();
        }

        var md = user.Has(Perm.MdView);
        var meters = md
            ? await Run("meter", "SELECT id, meter_no AS title, service_type AS d1, model AS d2, serial_no AS d3, status, NULL AS read_date FROM mdm.device WHERE LOWER(meter_no) LIKE @q OR LOWER(serial_no) LIKE @q", "meter_no", r => r.Title).ConfigureAwait(false)
            : none;
        var sps = md
            ? await Run(
                "service-point",
                "SELECT sp.id, sp.sp_no AS title, sp.service_type AS d1, " + (pii ? "sp.address_line" : "sp.tariff_code") + " AS d2, " + (pii ? "a.customer_name" : "NULL") + " AS d3, sp.status, NULL AS read_date " +
                "FROM mdm.service_point sp LEFT JOIN mdm.account a ON a.id = sp.account_id WHERE LOWER(sp.sp_no) LIKE @q" + (pii ? " OR LOWER(sp.address_line) LIKE @q OR LOWER(a.customer_name) LIKE @q" : string.Empty),
                "sp.sp_no", r => r.Title).ConfigureAwait(false)
            : none;
        var accounts = md
            ? await Run(
                "account",
                "SELECT id, account_no AS title, " + (pii ? "customer_name" : "NULL") + " AS d1, customer_class AS d2, NULL AS d3, status, NULL AS read_date FROM mdm.account WHERE LOWER(account_no) LIKE @q" + (pii ? " OR LOWER(customer_name) LIKE @q" : string.Empty),
                "account_no", r => r.Title).ConfigureAwait(false)
            : none;
        var exceptions = user.Has(Perm.ExcView)
            ? await Run("exception", "SELECT id, exception_no AS title, rule_code AS d1, meter_no AS d2, message AS d3, status, read_date FROM mdm.vee_exception WHERE LOWER(exception_no) LIKE @q OR LOWER(meter_no) LIKE @q OR LOWER(corr_id) LIKE @q", "created_at_utc DESC", r => r.Title).ConfigureAwait(false)
            : none;
        var imd = user.Has(Perm.IngView)
            ? await Run("imd", "SELECT id, batch_ref AS title, meter_no AS d1, channel_code AS d2, corr_id AS d3, status, read_date FROM mdm.imd WHERE read_date >= @since AND (LOWER(batch_ref) LIKE @q OR LOWER(corr_id) LIKE @q)", "received_at_utc DESC", r => $"{r.Id}|{r.ReadDate:yyyy-MM-dd}").ConfigureAwait(false)
            : none;
        var usage = user.Has(Perm.UsageView)
            ? await Run("usage", "SELECT u.id, u.txn_no AS title, sp.sp_no AS d1, u.idempotency_key AS d2, NULL AS d3, u.status, u.period_start AS read_date FROM mdm.usage_txn u JOIN mdm.service_point sp ON sp.id = u.service_point_id WHERE LOWER(u.txn_no) LIKE @q OR LOWER(sp.sp_no) LIKE @q OR LOWER(u.idempotency_key) LIKE @q", "u.calculated_at_utc DESC", r => r.Title).ConfigureAwait(false)
            : none;
        var messages = user.Has(Perm.IngView)
            ? await Run("message", "SELECT id, message_ref AS title, interface_code AS d1, corr_id AS d2, entity_ref AS d3, outcome AS status, NULL AS read_date FROM mdm.interface_message WHERE LOWER(message_ref) LIKE @q OR LOWER(corr_id) LIKE @q", "created_at_utc DESC", r => r.Title).ConfigureAwait(false)
            : none;

        return new SearchResultDto(term, meters, sps, accounts, exceptions, imd, usage, messages);
    }

    private static string? Join(params string?[] parts)
    {
        var p = parts.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        return p.Count == 0 ? null : string.Join(" · ", p);
    }

    private sealed record HitRow(long Id, string Title, string? D1, string? D2, string? D3, string? Status, DateOnly? ReadDate);
}
