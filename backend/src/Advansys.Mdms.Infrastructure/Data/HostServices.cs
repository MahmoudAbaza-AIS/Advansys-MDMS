using Advansys.Data;
using Advansys.Mdms.Application.Common;

namespace Advansys.Mdms.Infrastructure.Data;

/// <summary>Database readiness through the configured provider (moved from the API host, ADR-0009).</summary>
public sealed class DatabaseReadinessProbe(SqlDb db) : IReadinessProbe
{
    /// <inheritdoc/>
    public async Task<ReadinessResult> CheckAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            await using var s = await db.OpenAsync(cts.Token).ConfigureAwait(false);
            var version = await s.ScalarAsync<string>("SELECT MAX(model_version) FROM mdm.schema_version", null, cts.Token).ConfigureAwait(false);
            return new ReadinessResult(true, version, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return new ReadinessResult(false, null, ex.GetType().Name);
        }
    }
}

/// <summary>User and grant lookups for request authentication (moved from the API host, ADR-0009).</summary>
public sealed class UserDirectory(SqlDb db) : IUserDirectory
{
    /// <inheritdoc/>
    public async Task<DirectoryUser?> FindAsync(string username, CancellationToken cancellationToken)
    {
        await using var s = await db.OpenAsync(cancellationToken).ConfigureAwait(false);
        return await s.QuerySingleOrDefaultAsync<DirectoryUser>(
            "SELECT id, username, auth_source, is_active FROM mdm.app_user WHERE username = @u", new { u = username }, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<DirectoryUser> ProvisionSsoAsync(string username, string displayName, string? externalSubject, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var s = await db.OpenAsync(cancellationToken).ConfigureAwait(false);
        var id = await s.InsertReturningIdAsync(
            "INSERT INTO mdm.app_user (username, display_name, auth_source, external_subject, is_active, created_at_utc, created_by) VALUES (@u, @n, 'SSO', @sub, @a, @now, 'sso-provisioning')",
            "id",
            new { u = username, n = displayName, sub = externalSubject, a = true, now = nowUtc },
            cancellationToken).ConfigureAwait(false);
        return new DirectoryUser(id, username, "SSO", true);
    }

    /// <inheritdoc/>
    public async Task<DirectoryGrants> GrantsAsync(long userId, CancellationToken cancellationToken)
    {
        await using var s = await db.OpenAsync(cancellationToken).ConfigureAwait(false);
        var roles = await s.QueryAsync<string>(
            "SELECT r.code FROM mdm.user_role ur JOIN mdm.app_role r ON r.id = ur.role_id WHERE ur.user_id = @id ORDER BY r.code", new { id = userId }, cancellationToken).ConfigureAwait(false);
        var perms = await s.QueryAsync<string>(
            "SELECT DISTINCT rp.permission_code FROM mdm.user_role ur JOIN mdm.role_permission rp ON rp.role_id = ur.role_id WHERE ur.user_id = @id", new { id = userId }, cancellationToken).ConfigureAwait(false);
        return new DirectoryGrants(roles, perms.ToHashSet(StringComparer.Ordinal));
    }
}
