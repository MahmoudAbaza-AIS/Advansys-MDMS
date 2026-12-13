using Advansys.Data;
using Advansys.Mdms.Application.Common;

namespace Advansys.Mdms.Infrastructure.Data;

/// <summary>Calls the generated partition routines of the configured provider.</summary>
public sealed class PartitionMaintenance : IPartitionMaintenance
{
    /// <inheritdoc/>
    public async Task<int> EnsureAsync(DbSession session, DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        var p = new { p_from = firstDay, p_to = lastDay };
        switch (session.Dialect.Kind)
        {
            case DbProviderKind.PostgreSql:
                var hes = await session.ScalarAsync<int>("SELECT hes.ensure_partitions(@p_from, @p_to)", p, cancellationToken).ConfigureAwait(false);
                var mdm = await session.ScalarAsync<int>("SELECT mdm.ensure_partitions(@p_from, @p_to)", p, cancellationToken).ConfigureAwait(false);
                return hes + mdm;
            case DbProviderKind.SqlServer:
                await session.ExecuteAsync("EXEC mdm.usp_ensure_partitions @p_from, @p_to", p, cancellationToken).ConfigureAwait(false);
                return 0;
            default:
                // Oracle uses interval partitioning (or none); ODBC targets inherit the target database's routine.
                return 0;
        }
    }
}
