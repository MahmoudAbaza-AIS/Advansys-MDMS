using Advansys.Data;

namespace Advansys.Mdms.Application.Common;

/// <summary>One physical partition (PostgreSQL) or one partition range (SQL Server) of a partitioned table.</summary>
/// <param name="TableName">Qualified parent table, for example <c>mdm.interval_value</c>.</param>
/// <param name="PartitionName">Partition name recorded in <c>mdm.partition_archive</c>.</param>
/// <param name="RangeFrom">Inclusive lower bound.</param>
/// <param name="RangeTo">Exclusive upper bound.</param>
/// <param name="SelectSql">Provider statement that reads every row of the partition.</param>
/// <param name="SelectParameters">Parameters of <paramref name="SelectSql"/>.</param>
public sealed record PartitionInfo(string TableName, string PartitionName, DateOnly RangeFrom, DateOnly RangeTo, string SelectSql, IReadOnlyDictionary<string, object?>? SelectParameters);

/// <summary>Result of asking the provider to drop one archived partition.</summary>
public enum PartitionDropResult
{
    /// <summary>The partition was dropped by the guarded database function.</summary>
    Dropped,

    /// <summary>The provider has no guarded drop routine; the data stays in place.</summary>
    NotSupported,
}

/// <summary>Provider-specific partition discovery, partition reads and the guarded drop used by the archive job.</summary>
public interface IPartitionArchiveStore
{
    /// <summary>Lists the date-bounded partitions of a partitioned table. Unknown tables return an empty list.</summary>
    Task<IReadOnlyList<PartitionInfo>> ListPartitionsAsync(DbSession session, string tableName, CancellationToken cancellationToken = default);

    /// <summary>Counts the rows currently stored in the partition.</summary>
    Task<long> CountRowsAsync(DbSession session, PartitionInfo partition, CancellationToken cancellationToken = default);

    /// <summary>Writes every row of the partition to <paramref name="destination"/> as UTF-8 JSON lines and returns the row count.</summary>
    Task<long> WriteRowsAsync(DbSession session, PartitionInfo partition, Stream destination, CancellationToken cancellationToken = default);

    /// <summary>
    /// Drops the partition through the database routine that refuses unless a VERIFIED archive exists.
    /// Returns <see cref="PartitionDropResult.NotSupported"/> when the provider has no such routine.
    /// </summary>
    Task<PartitionDropResult> DropArchivedAsync(DbSession session, string tableName, string partitionName, CancellationToken cancellationToken = default);

    /// <summary>Tries to take the cross-process archive lock so two workers never archive the same partition at once.</summary>
    Task<bool> TryLockAsync(DbSession session, CancellationToken cancellationToken = default);

    /// <summary>Releases the archive lock.</summary>
    Task UnlockAsync(DbSession session, CancellationToken cancellationToken = default);
}
