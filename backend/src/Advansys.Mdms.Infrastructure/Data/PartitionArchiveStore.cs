using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;
using Advansys.Data;
using Advansys.Mdms.Application.Common;

namespace Advansys.Mdms.Infrastructure.Data;

/// <summary>
/// Provider-specific partition discovery, partition reads and the guarded drop used by the archive job.
/// Dropping is only possible on PostgreSQL through <c>mdm.drop_archived_partition</c>, which itself refuses
/// to drop a partition that has no VERIFIED archive.
/// </summary>
public sealed partial class PartitionArchiveStore : IPartitionArchiveStore
{
    private static readonly HashSet<string> KnownTables = new(StringComparer.Ordinal)
    {
        "hes.read_batch", "hes.interval_read", "hes.register_read",
        "mdm.imd", "mdm.measurement_day", "mdm.interval_value", "mdm.interval_change",
        "mdm.register_value", "mdm.interface_message", "mdm.audit_log",
    };

    // Partition key of each partitioned table; timestamp keys use UTC boundaries.
    private static readonly Dictionary<string, (string Column, bool Timestamp)> PartitionKeys = new(StringComparer.Ordinal)
    {
        ["hes.read_batch"] = ("read_date", false),
        ["hes.interval_read"] = ("read_date", false),
        ["hes.register_read"] = ("read_date", false),
        ["mdm.imd"] = ("read_date", false),
        ["mdm.measurement_day"] = ("read_date", false),
        ["mdm.interval_value"] = ("interval_start_utc", true),
        ["mdm.interval_change"] = ("interval_start_utc", true),
        ["mdm.register_value"] = ("read_date", false),
        ["mdm.interface_message"] = ("created_at_utc", true),
        ["mdm.audit_log"] = ("occurred_at_utc", true),
    };

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PartitionInfo>> ListPartitionsAsync(DbSession session, string tableName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!KnownTables.Contains(tableName))
        {
            return [];
        }

        var kind = session.Dialect.Kind;
        if (kind is DbProviderKind.PostgreSql or DbProviderKind.Odbc)
        {
            try
            {
                return await ListPostgreSqlAsync(session, tableName, cancellationToken).ConfigureAwait(false);
            }
            catch (DbException) when (kind == DbProviderKind.Odbc)
            {
                return await ListSqlServerAsync(session, tableName, cancellationToken).ConfigureAwait(false);
            }
        }

        if (kind == DbProviderKind.SqlServer)
        {
            return await ListSqlServerAsync(session, tableName, cancellationToken).ConfigureAwait(false);
        }

        // Oracle interval partitioning: discovery is not implemented; nothing is archived and nothing is dropped.
        return [];
    }

    /// <inheritdoc/>
    public async Task<long> CountRowsAsync(DbSession session, PartitionInfo partition, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(partition);
        return await session.ScalarAsync<long>($"SELECT COUNT(*) FROM ({partition.SelectSql}) archive_rows", partition.SelectParameters, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<long> WriteRowsAsync(DbSession session, PartitionInfo partition, Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(partition);
        ArgumentNullException.ThrowIfNull(destination);
        await using var cmd = session.Connection.CreateCommand();
        cmd.Transaction = session.Transaction;
        cmd.CommandTimeout = 600;
        var rewritten = SqlParameterRewriter.Rewrite(partition.SelectSql, partition.SelectParameters ?? new Dictionary<string, object?>(), session.Dialect);
        cmd.CommandText = rewritten.Sql;
        foreach (var (name, value) in rewritten.Parameters)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = session.Dialect.PositionalParameters ? string.Empty : name;
            p.Value = value ?? DBNull.Value;
            cmd.Parameters.Add(p);
        }

        long rows = 0;
        await using var writer = new StreamWriter(destination, new System.Text.UTF8Encoding(false), 1 << 16, leaveOpen: true) { NewLine = "\n" };
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var names = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var row = new Dictionary<string, object?>(names.Length, StringComparer.Ordinal);
            for (var i = 0; i < names.Length; i++)
            {
                row[names[i]] = reader.IsDBNull(i) ? null : Normalise(reader.GetValue(i));
            }

            await writer.WriteLineAsync(System.Text.Json.JsonSerializer.Serialize(row).AsMemory(), cancellationToken).ConfigureAwait(false);
            rows++;
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        return rows;
    }

    /// <inheritdoc/>
    public async Task<PartitionDropResult> DropArchivedAsync(DbSession session, string tableName, string partitionName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Dialect.Kind != DbProviderKind.PostgreSql)
        {
            return PartitionDropResult.NotSupported;
        }

        if (!KnownTables.Contains(tableName) || !Identifier().IsMatch(partitionName))
        {
            throw new InvalidOperationException($"Refusing to drop unknown partition {tableName}.{partitionName}.");
        }

        // The function is SECURITY DEFINER and raises an error unless a VERIFIED archive exists for this partition.
        await session.ExecuteAsync("SELECT mdm.drop_archived_partition(@p_table, @p_partition)", new { p_table = tableName, p_partition = partitionName }, cancellationToken).ConfigureAwait(false);
        return PartitionDropResult.Dropped;
    }

    /// <inheritdoc/>
    public async Task<bool> TryLockAsync(DbSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Dialect.Kind == DbProviderKind.PostgreSql)
        {
            return await session.ScalarAsync<bool>("SELECT pg_try_advisory_lock(hashtext('advansys_mdms_archive'))", null, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <inheritdoc/>
    public async Task UnlockAsync(DbSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Dialect.Kind == DbProviderKind.PostgreSql)
        {
            await session.ScalarAsync<bool>("SELECT pg_advisory_unlock(hashtext('advansys_mdms_archive'))", null, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<IReadOnlyList<PartitionInfo>> ListPostgreSqlAsync(DbSession session, string tableName, CancellationToken ct)
    {
        var dot = tableName.IndexOf('.', StringComparison.Ordinal);
        var schema = tableName[..dot];
        var table = tableName[(dot + 1)..];
        var rows = await session.QueryAsync<ViewRow>(
            "SELECT schema_name, table_name, partition_name, bounds FROM mdm.v_partition WHERE schema_name = @s AND table_name = @t ORDER BY partition_name",
            new { s = schema, t = table }, ct).ConfigureAwait(false);
        var list = new List<PartitionInfo>();
        foreach (var r in rows)
        {
            if (!Identifier().IsMatch(r.PartitionName) || r.Bounds is null)
            {
                continue;
            }

            var m = Bounds().Match(r.Bounds);
            if (!m.Success || !TryDate(m.Groups["from"].Value, out var from) || !TryDate(m.Groups["to"].Value, out var to))
            {
                continue; // DEFAULT or list partitions have no date range and are never archived
            }

            // Read through the parent table: the application role has privileges on the parent, while privileges on
            // partitions created later are not granted to it. The range predicate selects exactly this partition.
            var (column, timestamp) = PartitionKeys[tableName];
            object fromValue = timestamp ? DateTime.SpecifyKind(from.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc) : from;
            object toValue = timestamp ? DateTime.SpecifyKind(to.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc) : to;
            list.Add(new PartitionInfo(
                tableName,
                r.PartitionName,
                from,
                to,
                $"SELECT * FROM {schema}.{table} WHERE {column} >= @archive_from AND {column} < @archive_to",
                new Dictionary<string, object?> { ["archive_from"] = fromValue, ["archive_to"] = toValue }));
        }

        return list;
    }

    private static async Task<IReadOnlyList<PartitionInfo>> ListSqlServerAsync(DbSession session, string tableName, CancellationToken ct)
    {
        // SQL Server partitions are ranges inside one table. Each range is exported through a predicate on the
        // partition column; RANGE RIGHT means a boundary value belongs to the partition on its right.
        var rows = await session.QueryAsync<SqlServerRow>(
            "SELECT p.partition_number, c.name AS column_name, pf.boundary_value_on_right, " +
            "CAST(prv_from.value AS datetime2(3)) AS range_from, CAST(prv_to.value AS datetime2(3)) AS range_to " +
            "FROM sys.partitions p " +
            "JOIN sys.indexes i ON i.object_id = p.object_id AND i.index_id = p.index_id AND i.index_id IN (0, 1) " +
            "JOIN sys.partition_schemes ps ON ps.data_space_id = i.data_space_id " +
            "JOIN sys.partition_functions pf ON pf.function_id = ps.function_id " +
            "JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.partition_ordinal = 1 " +
            "JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id " +
            "LEFT JOIN sys.partition_range_values prv_from ON prv_from.function_id = pf.function_id AND prv_from.boundary_id = p.partition_number - 1 " +
            "LEFT JOIN sys.partition_range_values prv_to ON prv_to.function_id = pf.function_id AND prv_to.boundary_id = p.partition_number " +
            "WHERE p.object_id = OBJECT_ID(@t) ORDER BY p.partition_number",
            new { t = tableName }, ct).ConfigureAwait(false);
        var list = new List<PartitionInfo>();
        var dot = tableName.IndexOf('.', StringComparison.Ordinal);
        var table = tableName[(dot + 1)..];
        foreach (var r in rows)
        {
            if (r.RangeFrom is null || r.RangeTo is null || !Identifier().IsMatch(r.ColumnName))
            {
                continue; // open-ended first and last partitions are kept
            }

            var from = DateOnly.FromDateTime(r.RangeFrom.Value);
            var to = DateOnly.FromDateTime(r.RangeTo.Value);
            var lower = r.BoundaryValueOnRight ? ">=" : ">";
            var upper = r.BoundaryValueOnRight ? "<" : "<=";
            var name = $"{table}_p{r.PartitionNumber.ToString(CultureInfo.InvariantCulture)}_{from:yyyyMMdd}";
            list.Add(new PartitionInfo(
                tableName,
                name,
                from,
                to,
                $"SELECT * FROM {tableName} WHERE {r.ColumnName} {lower} @archive_from AND {r.ColumnName} {upper} @archive_to",
                new Dictionary<string, object?> { ["archive_from"] = r.RangeFrom.Value, ["archive_to"] = r.RangeTo.Value }));
        }

        return list;
    }

    private static object Normalise(object value) => value switch
    {
        DateTime dt => dt.ToString(dt.TimeOfDay == TimeSpan.Zero && dt.Kind == DateTimeKind.Unspecified ? "yyyy-MM-ddTHH:mm:ss" : "yyyy-MM-ddTHH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture),
        DateTimeOffset dto => dto.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TimeOnly t => t.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
        byte[] b => Convert.ToBase64String(b),
        _ => value,
    };

    private static bool TryDate(string text, out DateOnly date)
    {
        var day = text.Length >= 10 ? text[..10] : text;
        return DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    [GeneratedRegex("^[a-z_][a-z0-9_]*$")]
    private static partial Regex Identifier();

    [GeneratedRegex(@"FROM \('(?<from>[^']+)'\) TO \('(?<to>[^']+)'\)")]
    private static partial Regex Bounds();

    private sealed record ViewRow(string SchemaName, string TableName, string PartitionName, string? Bounds);

    private sealed record SqlServerRow(int PartitionNumber, string ColumnName, bool BoundaryValueOnRight, DateTime? RangeFrom, DateTime? RangeTo);
}
