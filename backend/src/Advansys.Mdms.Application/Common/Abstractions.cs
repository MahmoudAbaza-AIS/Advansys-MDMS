using System.Globalization;
using System.Text.Json;
using Advansys.Data;

namespace Advansys.Mdms.Application.Common;

/// <summary>A field-level validation error.</summary>
public sealed record FieldError(string Field, string Code, string Message);

/// <summary>An expected error mapped to an HTTP problem response with a stable code.</summary>
public sealed class AppException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="AppException"/> class.</summary>
    public AppException(int status, string code, string message, IReadOnlyList<FieldError>? errors = null)
        : base(message)
    {
        this.Status = status;
        this.Code = code;
        this.Errors = errors ?? [];
    }

    /// <summary>Initializes a new instance of the <see cref="AppException"/> class.</summary>
    public AppException()
        : this(500, "error", "Error")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="AppException"/> class.</summary>
    public AppException(string message)
        : this(500, "error", message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="AppException"/> class.</summary>
    public AppException(string message, Exception innerException)
        : base(message, innerException)
    {
        this.Status = 500;
        this.Code = "error";
        this.Errors = [];
    }

    /// <summary>Gets the HTTP status.</summary>
    public int Status { get; }

    /// <summary>Gets the stable error code.</summary>
    public string Code { get; }

    /// <summary>Gets field errors (validation only).</summary>
    public IReadOnlyList<FieldError> Errors { get; }

    /// <summary>401: no signed-in user.</summary>
    public static AppException Unauthorized() => new(401, "unauthorized", "Sign-in required.");

    /// <summary>403: missing permission.</summary>
    public static AppException Forbidden(string permission) => new(403, "forbidden", $"Permission '{permission}' is required.");

    /// <summary>400: validation failed.</summary>
    public static AppException Validation(IReadOnlyList<FieldError> errors) => new(400, "validation", "The request is not valid.", errors);

    /// <summary>400: one field is invalid.</summary>
    public static AppException Invalid(string field, string message) => Validation([new FieldError(field, "invalid", message)]);

    /// <summary>404: not found.</summary>
    public static AppException NotFound(string what) => new(404, "not_found", $"{what} was not found.");

    /// <summary>409: business rule violated.</summary>
    public static AppException Conflict(string code, string message) => new(409, code, message);

    /// <summary>409: optimistic concurrency conflict.</summary>
    public static AppException Concurrency() => new(409, "concurrency", "The record was changed by someone else. Reload and try again.");
}

/// <summary>The user on whose behalf a request runs.</summary>
public interface ICurrentUser
{
    /// <summary>Gets a value indicating whether a user is signed in.</summary>
    bool IsAuthenticated { get; }

    /// <summary>Gets the user id (mdm.app_user.id), when known.</summary>
    long? UserId { get; }

    /// <summary>Gets the user name (or "system" for background work).</summary>
    string Username { get; }

    /// <summary>Gets the role codes.</summary>
    IReadOnlyList<string> Roles { get; }

    /// <summary>Gets the effective permission codes.</summary>
    IReadOnlySet<string> Permissions { get; }

    /// <summary>Gets the correlation id of the current operation.</summary>
    string CorrelationId { get; }

    /// <summary>Gets the client IP address, when known.</summary>
    string? ClientIp { get; }

    /// <summary>Whether the user holds a permission.</summary>
    bool Has(string permission) => this.Permissions.Contains(permission);
}

/// <summary>Database access for one scope (request or worker iteration), with a nestable transaction.</summary>
public interface IUnitOfWork
{
    /// <summary>Gets the open session (opened lazily).</summary>
    ValueTask<DbSession> SessionAsync(CancellationToken cancellationToken = default);

    /// <summary>Begins a transaction unless one is open. Returns true when this call started it (outermost).</summary>
    Task<bool> BeginAsync(CancellationToken cancellationToken = default);

    /// <summary>Commits the outermost transaction.</summary>
    Task CommitAsync(CancellationToken cancellationToken = default);

    /// <summary>Rolls back the outermost transaction.</summary>
    Task RollbackAsync(CancellationToken cancellationToken = default);

    /// <summary>Leaves a Begin scope.</summary>
    void Leave(bool outermost);
}

/// <summary>Records audit entries for the current command; written before commit, hash-chained.</summary>
public interface IAuditWriter
{
    /// <summary>Records an audit entry (serialised to JSON).</summary>
    void Record(string action, string entityType, string? entityId, object? before = null, object? after = null, string? note = null);

    /// <summary>Writes pending entries inside the open transaction.</summary>
    Task FlushAsync(CancellationToken cancellationToken = default);

    /// <summary>Confirms the written entries (after commit).</summary>
    void Committed();

    /// <summary>Discards the written entries (after rollback).</summary>
    void RolledBack();
}

/// <summary>Run-time settings from mdm.app_setting.</summary>
public interface ISettings
{
    /// <summary>Gets a setting value, or the fallback.</summary>
    Task<string> GetAsync(string key, string fallback, CancellationToken cancellationToken = default);

    /// <summary>Gets an integer setting.</summary>
    async Task<int> GetIntAsync(string key, int fallback, CancellationToken cancellationToken = default)
        => int.TryParse(await this.GetAsync(key, fallback.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    /// <summary>Gets a boolean setting.</summary>
    async Task<bool> GetBoolAsync(string key, bool fallback, CancellationToken cancellationToken = default)
        => bool.TryParse(await this.GetAsync(key, fallback ? "true" : "false", cancellationToken).ConfigureAwait(false), out var v) ? v : fallback;

    /// <summary>Drops cached values.</summary>
    void Invalidate();
}

/// <summary>A page of results.</summary>
public sealed record Paged<T>(IReadOnlyList<T> Items, long Total, int Page, int Size);

/// <summary>Paging and search input shared by list queries.</summary>
public record PageQuery
{
    /// <summary>Gets the 1-based page.</summary>
    public int? Page { get; init; }

    /// <summary>Gets the page size (at most 500).</summary>
    public int? Size { get; init; }

    /// <summary>Gets the free-text search.</summary>
    public string? Q { get; init; }

    /// <summary>Normalised page.</summary>
    public int SafePage => Math.Max(1, this.Page ?? 1);

    /// <summary>Normalised size.</summary>
    public int SafeSize => Math.Clamp(this.Size ?? 50, 1, 500);

    /// <summary>Offset of the first row.</summary>
    public int Offset => (this.SafePage - 1) * this.SafeSize;

    /// <summary>LIKE pattern for <see cref="Q"/> (lower-case), or null.</summary>
    public string? Like => string.IsNullOrWhiteSpace(this.Q) ? null : "%" + this.Q.Trim().ToLowerInvariant().Replace("%", string.Empty, StringComparison.Ordinal) + "%";
}

/// <summary>SQL helpers for portable list queries.</summary>
public static class Sql
{
    /// <summary>Runs a COUNT and a paged SELECT with the same WHERE clause.</summary>
    public static async Task<Paged<T>> PageAsync<T>(DbSession s, string select, string fromWhere, string orderBy, Dictionary<string, object?> args, PageQuery page, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(page);
        var total = await s.ScalarAsync<long>($"SELECT COUNT(*) {fromWhere}", args, ct).ConfigureAwait(false);
        args["offset"] = page.Offset;
        args["limit"] = page.SafeSize;
        var rows = await s.QueryAsync<T>(s.Dialect.Page($"SELECT {select} {fromWhere} ORDER BY {orderBy}", "offset", "limit"), args, ct).ConfigureAwait(false);
        return new Paged<T>(rows, total, page.SafePage, page.SafeSize);
    }

    /// <summary>Serialises a value to JSON for storage.</summary>
    public static SqlJson Json(object value) => new(JsonSerializer.Serialize(value, JsonOptions));

    /// <summary>JSON options used for stored documents (camelCase).</summary>
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web);
}

/// <summary>Permission codes (mdm.app_permission).</summary>
public static class Perm
{
#pragma warning disable CS1591
    public const string MdView = "md.view";
    public const string MdEdit = "md.edit";
    public const string InstEdit = "inst.edit";
    public const string ImportRun = "import.run";
    public const string SyncWrite = "sync.write";
    public const string IngView = "ing.view";
    public const string IngReprocess = "ing.reprocess";
    public const string MeasView = "meas.view";
    public const string MeasEdit = "meas.edit";
    public const string ExcView = "exc.view";
    public const string ExcWork = "exc.work";
    public const string ExcAssign = "exc.assign";
    public const string VeeView = "vee.view";
    public const string VeeConfig = "vee.config";
    public const string EventView = "event.view";
    public const string EventAck = "event.ack";
    public const string CmdView = "cmd.view";
    public const string CmdRequest = "cmd.request";
    public const string CmdApprove = "cmd.approve";
    public const string UsageView = "usage.view";
    public const string UsageRun = "usage.run";
    public const string OutSend = "out.send";
    public const string ReportView = "report.view";
    public const string AuditView = "audit.view";
    public const string PiiView = "pii.view";
    public const string AdminUsers = "admin.users";
    public const string AdminRoles = "admin.roles";
    public const string AdminSettings = "admin.settings";
#pragma warning restore CS1591
}

/// <summary>Generates readable unique business numbers (e.g. EXC-20261213-AB12CD).</summary>
public static class Numbers
{
    /// <summary>Creates a number with a prefix, the UTC date and 6 random base-32 characters.</summary>
    public static string New(string prefix, DateTime utcNow)
    {
        const string alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        Span<byte> bytes = stackalloc byte[6];
        System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
        var chars = new char[6];
        for (var i = 0; i < 6; i++)
        {
            chars[i] = alphabet[bytes[i] % alphabet.Length];
        }

        return $"{prefix}-{utcNow:yyMMdd}-{new string(chars)}";
    }
}

/// <summary>Creates missing date partitions (provider specific; Oracle interval partitioning needs nothing).</summary>
public interface IPartitionMaintenance
{
    /// <summary>Ensures hes and mdm partitions exist for every day/month touching [firstDay, lastDay]. Returns partitions created.</summary>
    Task<int> EnsureAsync(DbSession session, DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken = default);
}
