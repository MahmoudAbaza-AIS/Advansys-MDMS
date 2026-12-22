namespace Advansys.Mdms.Application.Common;

/// <summary>Result of a database readiness probe.</summary>
/// <param name="Ready">True when the database answered in time.</param>
/// <param name="SchemaVersion">Installed model version from <c>mdm.schema_version</c>, when ready.</param>
/// <param name="Error">Exception type name, when not ready (no message, so no connection details leak).</param>
public sealed record ReadinessResult(bool Ready, string? SchemaVersion, string? Error);

/// <summary>
/// Checks that the database answers. Implemented in Infrastructure so the API host holds no SQL and references no
/// data-access type (ADR-0009).
/// </summary>
public interface IReadinessProbe
{
    /// <summary>Opens a connection and reads the schema version within <paramref name="timeout"/>.</summary>
    Task<ReadinessResult> CheckAsync(TimeSpan timeout, CancellationToken cancellationToken);
}

/// <summary>An application user as stored in <c>mdm.app_user</c>.</summary>
public sealed record DirectoryUser(long Id, string Username, string AuthSource, bool IsActive);

/// <summary>Roles and effective permissions of a user.</summary>
public sealed record DirectoryGrants(IReadOnlyList<string> Roles, IReadOnlySet<string> Permissions);

/// <summary>
/// Reads application users and their grants for request authentication. Implemented in Infrastructure (ADR-0009).
/// </summary>
public interface IUserDirectory
{
    /// <summary>Finds a user by username, or null.</summary>
    Task<DirectoryUser?> FindAsync(string username, CancellationToken cancellationToken);

    /// <summary>
    /// Creates an SSO user with no roles on first sign-in (ASSUMPTION Q-16: an administrator grants roles later).
    /// </summary>
    Task<DirectoryUser> ProvisionSsoAsync(string username, string displayName, string? externalSubject, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Roles (ordered by code) and the distinct permission codes granted through them.</summary>
    Task<DirectoryGrants> GrantsAsync(long userId, CancellationToken cancellationToken);
}
