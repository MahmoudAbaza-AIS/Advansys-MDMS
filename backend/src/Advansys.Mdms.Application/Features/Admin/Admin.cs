using Advansys.Data;
using System.Globalization;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Auth;
using Advansys.Mdms.Application.Messaging;
using Advansys.Mdms.Application.Security;
using Advansys.Mdms.Domain.Audit;

namespace Advansys.Mdms.Application.Features.Admin;

#pragma warning disable CS1591

public sealed record UserDto(long Id, string Username, string DisplayName, string? Email, string AuthSource, bool IsActive, string Locale, short FailedLoginCount, DateTime? LockedUntilUtc, DateTime? LastLoginUtc, IReadOnlyList<string> Roles, int RowVersion);

[RequiresPermission(Perm.AdminUsers)]
public sealed record ListUsers : PageQuery, IQuery<Paged<UserDto>>;

[RequiresPermission(Perm.AdminUsers)]
public sealed record SaveUser(long? Id, string Username, string DisplayName, string? Email, string AuthSource, bool IsActive, IReadOnlyList<string> Roles, string? Password, int? RowVersion) : ICommand<long>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Username) || this.Username.Length > 64) { yield return new("username", "invalid", "User name is required (max 64)."); }
        if (string.IsNullOrWhiteSpace(this.DisplayName)) { yield return new("displayName", "required", "Display name is required."); }
        if (this.AuthSource is not ("LOCAL" or "SSO")) { yield return new("authSource", "invalid", "LOCAL or SSO."); }
        if (this.Id is null && this.AuthSource == "LOCAL" && string.IsNullOrEmpty(this.Password)) { yield return new("password", "required", "A password is required for a new local user."); }
        if (!string.IsNullOrEmpty(this.Password)) { foreach (var e in PasswordPolicy.Check("password", this.Password)) { yield return e; } }
    }
}

[RequiresPermission(Perm.AdminUsers)]
public sealed record UnlockUser(long Id) : ICommand<bool>;

public sealed record RoleDto(long Id, string Code, string Name, string? Description, bool IsSystem, IReadOnlyList<RoleGrant> Permissions, long Users);

public sealed record RoleGrant(string Code, string Origin);

[RequiresPermission(Perm.AdminRoles)]
public sealed record ListRoles : IQuery<IReadOnlyList<RoleDto>>;

/// <summary>Creates or changes a role and its grants. Changed grants are recorded with origin ADMIN.</summary>
[RequiresPermission(Perm.AdminRoles)]
public sealed record SaveRole(long? Id, string Code, string Name, string? Description, IReadOnlyList<string> Permissions) : ICommand<long>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Code) || this.Code.Length > 20) { yield return new("code", "invalid", "Code is required (max 20)."); }
        if (string.IsNullOrWhiteSpace(this.Name)) { yield return new("name", "required", "Name is required."); }
    }
}

[RequiresPermission(Perm.AdminRoles)]
public sealed record DeleteRole(long Id) : ICommand<bool>;

public sealed record PermissionDto(string Code, string Description, string Category);

[RequiresPermission(Perm.AdminRoles)]
public sealed record ListPermissions : IQuery<IReadOnlyList<PermissionDto>>;

public sealed record SettingDto(string SettingKey, string SettingValue, string ValueType, string? Description, string? UpdatedBy, DateTime? UpdatedAtUtc);

[RequiresPermission(Perm.AdminSettings)]
public sealed record ListSettings : IQuery<IReadOnlyList<SettingDto>>;

[RequiresPermission(Perm.AdminSettings)]
public sealed record UpdateSetting(string Key, string Value) : ICommand<bool>;

public sealed record RetentionDto(string TableName, int? KeepDays, string PartitionGrain, bool ArchiveBeforeDrop, bool IsEnabled, string? UpdatedBy, DateTime? UpdatedAtUtc);

[RequiresPermission(Perm.AdminSettings)]
public sealed record ListRetention : IQuery<IReadOnlyList<RetentionDto>>;

/// <summary>Changes a retention policy. Archive-before-drop cannot be switched off (no deletion without a verified archive).</summary>
[RequiresPermission(Perm.AdminSettings)]
public sealed record UpdateRetention(string Table, int? KeepDays, bool IsEnabled) : ICommand<bool>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (this.IsEnabled && this.KeepDays is null) { yield return new("keepDays", "required", "A retention period is required to enable retention."); }
        if (this.KeepDays is < 1) { yield return new("keepDays", "invalid", "At least 1 day."); }
    }
}

public sealed record JobRunDto(long Id, string JobName, string? WorkerId, DateTime StartedAtUtc, DateTime? FinishedAtUtc, string Status, long ItemsProcessed, string? ErrorText);

[RequiresPermission(Perm.IngView)]
public sealed record ListJobRuns : PageQuery, IQuery<Paged<JobRunDto>>
{
    public string? JobName { get; init; }
}

public sealed record InterfaceDto(string Code, string Name, string Direction, string SourceName, string TargetName, string Protocol, bool IsActive, long Last24h, long Failed24h);

[RequiresPermission(Perm.IngView)]
public sealed record ListInterfaces : IQuery<IReadOnlyList<InterfaceDto>>;

public sealed record InterfaceMessageDto(long Id, string InterfaceCode, string? MessageRef, string? CorrId, string Direction, string Outcome, string? EntityType, string? EntityRef, string? ErrorText, string? Actor, DateTime CreatedAtUtc);

[RequiresPermission(Perm.IngView)]
public sealed record ListInterfaceMessages : PageQuery, IQuery<Paged<InterfaceMessageDto>>
{
    public string? InterfaceCode { get; init; }

    public string? Outcome { get; init; }

    public string? CorrId { get; init; }
}

public sealed record AuditDto(long Id, DateTime OccurredAtUtc, string Username, string? RoleCodes, string Action, string EntityType, string? EntityId, string? BeforeData, string? AfterData, string? Note, string? ClientIp, string? CorrId, string ChainId, long ChainSeq, string? PrevHash, string RowHash);

[RequiresPermission(Perm.AuditView)]
public sealed record SearchAudit : PageQuery, IQuery<Paged<AuditDto>>
{
    public string? Username { get; init; }

    public string? Action { get; init; }

    public string? EntityType { get; init; }

    public string? EntityId { get; init; }

    public DateTime? FromUtc { get; init; }

    public DateTime? ToUtc { get; init; }
}

/// <summary>Exports the audit log as CSV with the same filters as <see cref="SearchAudit"/> (all matching rows, newest first).</summary>
[RequiresPermission(Perm.AuditView)]
public sealed record ExportAudit : IQuery<IReadOnlyList<AuditDto>>
{
    public string? Username { get; init; }

    public string? Action { get; init; }

    public string? EntityType { get; init; }

    public string? EntityId { get; init; }

    public DateTime? FromUtc { get; init; }

    public DateTime? ToUtc { get; init; }

    public string? Q { get; init; }
}

public sealed record AuditVerification(bool Valid, long RowsChecked, int Chains, IReadOnlyList<string> Problems, DateTime CheckedAtUtc);

/// <summary>Recomputes every row hash and checks the chain links and sequence numbers.</summary>
[RequiresPermission(Perm.AuditView)]
public sealed record VerifyAudit : IQuery<AuditVerification>;

#pragma warning restore CS1591

internal sealed class AdminHandlers(IUnitOfWork uow, ICurrentUser me, IAuditWriter audit, ISettings settings, TimeProvider clock) :
    IRequestHandler<ListUsers, Paged<UserDto>>,
    IRequestHandler<SaveUser, long>,
    IRequestHandler<UnlockUser, bool>,
    IRequestHandler<ListRoles, IReadOnlyList<RoleDto>>,
    IRequestHandler<SaveRole, long>,
    IRequestHandler<DeleteRole, bool>,
    IRequestHandler<ListPermissions, IReadOnlyList<PermissionDto>>,
    IRequestHandler<ListSettings, IReadOnlyList<SettingDto>>,
    IRequestHandler<UpdateSetting, bool>,
    IRequestHandler<ListRetention, IReadOnlyList<RetentionDto>>,
    IRequestHandler<UpdateRetention, bool>,
    IRequestHandler<ListJobRuns, Paged<JobRunDto>>,
    IRequestHandler<ListInterfaces, IReadOnlyList<InterfaceDto>>,
    IRequestHandler<ListInterfaceMessages, Paged<InterfaceMessageDto>>,
    IRequestHandler<SearchAudit, Paged<AuditDto>>,
    IRequestHandler<ExportAudit, IReadOnlyList<AuditDto>>,
    IRequestHandler<VerifyAudit, AuditVerification>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Paged<UserDto>> Handle(ListUsers request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var page = await Sql.PageAsync<UserRow>(
            s, "id, username, display_name, email, auth_source, is_active, locale, failed_login_count, locked_until_utc, last_login_utc, row_version",
            "FROM mdm.app_user WHERE (@q IS NULL OR LOWER(username) LIKE @q OR LOWER(display_name) LIKE @q)", "username", new Dictionary<string, object?> { ["q"] = TypedNull.Of(request.Like) }, request, cancellationToken).ConfigureAwait(false);
        var roles = await s.QueryAsync<UserRoleRow>("SELECT ur.user_id, r.code FROM mdm.user_role ur JOIN mdm.app_role r ON r.id = ur.role_id", null, cancellationToken).ConfigureAwait(false);
        var showPii = me.Has(Perm.PiiView);
        return new Paged<UserDto>(
            page.Items.Select(u => new UserDto(u.Id, u.Username, u.DisplayName, showPii ? u.Email : null, u.AuthSource, u.IsActive, u.Locale, u.FailedLoginCount, u.LockedUntilUtc, u.LastLoginUtc, roles.Where(r => r.UserId == u.Id).Select(r => r.Code).Order(StringComparer.Ordinal).ToList(), u.RowVersion)).ToList(),
            page.Total, page.Page, page.Size);
    }

    public async Task<long> Handle(SaveUser request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var roleIds = new List<long>();
        foreach (var code in request.Roles.Distinct(StringComparer.Ordinal))
        {
            roleIds.Add(await s.ScalarAsync<long?>("SELECT id FROM mdm.app_role WHERE code = @c", new { c = code }, cancellationToken).ConfigureAwait(false) ?? throw AppException.Invalid("roles", $"Unknown role {code}."));
        }

        long id;
        if (request.Id is { } existingId)
        {
            var rv = await s.ScalarAsync<int?>("SELECT row_version FROM mdm.app_user WHERE id = @id", new { id = existingId }, cancellationToken).ConfigureAwait(false) ?? throw AppException.NotFound("User");
            if (request.RowVersion is { } v && v != rv)
            {
                throw AppException.Concurrency();
            }

            if (existingId == me.UserId && !request.IsActive)
            {
                throw AppException.Conflict("self_deactivate", "You cannot deactivate yourself.");
            }

            await s.ExecuteAsync(
                "UPDATE mdm.app_user SET display_name = @n, email = @e, auth_source = @a, is_active = @act, password_hash = COALESCE(@ph, password_hash), updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id",
                new { n = request.DisplayName, e = request.Email, a = request.AuthSource, act = request.IsActive, ph = string.IsNullOrEmpty(request.Password) ? null : PasswordHasher.Hash(request.Password), now = this.Now, by = me.Username, id = existingId },
                cancellationToken).ConfigureAwait(false);
            await s.ExecuteAsync("DELETE FROM mdm.user_role WHERE user_id = @id", new { id = existingId }, cancellationToken).ConfigureAwait(false);
            id = existingId;
        }
        else
        {
            if (await s.ScalarAsync<long?>("SELECT id FROM mdm.app_user WHERE username = @u", new { u = request.Username.Trim() }, cancellationToken).ConfigureAwait(false) is not null)
            {
                throw AppException.Invalid("username", "User name is taken.");
            }

            id = await s.InsertReturningIdAsync(
                "INSERT INTO mdm.app_user (username, display_name, email, auth_source, password_hash, is_active, created_at_utc, created_by) VALUES (@u, @n, @e, @a, @ph, @act, @now, @by)",
                "id",
                new { u = request.Username.Trim(), n = request.DisplayName, e = request.Email, a = request.AuthSource, ph = string.IsNullOrEmpty(request.Password) ? null : PasswordHasher.Hash(request.Password), act = request.IsActive, now = this.Now, by = me.Username },
                cancellationToken).ConfigureAwait(false);
        }

        foreach (var r in roleIds)
        {
            await s.ExecuteAsync("INSERT INTO mdm.user_role (user_id, role_id) VALUES (@u, @r)", new { u = id, r }, cancellationToken).ConfigureAwait(false);
        }

        audit.Record(request.Id is null ? "USER_CREATED" : "USER_UPDATED", "user", id.ToString(CultureInfo.InvariantCulture), after: request with { Password = request.Password is null ? null : "***" });
        return id;
    }

    public async Task<bool> Handle(UnlockUser request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync("UPDATE mdm.app_user SET failed_login_count = 0, locked_until_utc = NULL, row_version = row_version + 1 WHERE id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false);
        audit.Record("USER_UNLOCKED", "user", request.Id.ToString(CultureInfo.InvariantCulture));
        return true;
    }

    public async Task<IReadOnlyList<RoleDto>> Handle(ListRoles request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var roles = await s.QueryAsync<RoleRow>("SELECT r.id, r.code, r.name, r.description, r.is_system, (SELECT COUNT(*) FROM mdm.user_role ur WHERE ur.role_id = r.id) AS users FROM mdm.app_role r ORDER BY r.code", null, cancellationToken).ConfigureAwait(false);
        var grants = await s.QueryAsync<GrantRow>("SELECT role_id, permission_code, origin FROM mdm.role_permission ORDER BY permission_code", null, cancellationToken).ConfigureAwait(false);
        return roles.Select(r => new RoleDto(r.Id, r.Code, r.Name, r.Description, r.IsSystem, grants.Where(g => g.RoleId == r.Id).Select(g => new RoleGrant(g.PermissionCode, g.Origin)).ToList(), r.Users)).ToList();
    }

    public async Task<long> Handle(SaveRole request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var known = (await s.QueryAsync<string>("SELECT code FROM mdm.app_permission", null, cancellationToken).ConfigureAwait(false)).ToHashSet(StringComparer.Ordinal);
        var unknown = request.Permissions.Where(p => !known.Contains(p)).ToList();
        if (unknown.Count > 0)
        {
            throw AppException.Invalid("permissions", "Unknown permission(s): " + string.Join(", ", unknown));
        }

        long id;
        IReadOnlyList<GrantRow> before = [];
        if (request.Id is { } existing)
        {
            var code = await s.ScalarAsync<string>("SELECT code FROM mdm.app_role WHERE id = @id", new { id = existing }, cancellationToken).ConfigureAwait(false) ?? throw AppException.NotFound("Role");
            if (code == "ADM" && !request.Permissions.Contains(Perm.AdminRoles))
            {
                throw AppException.Conflict("lockout", "ADM must keep admin.roles, otherwise nobody can manage roles.");
            }

            before = await s.QueryAsync<GrantRow>("SELECT role_id, permission_code, origin FROM mdm.role_permission WHERE role_id = @id", new { id = existing }, cancellationToken).ConfigureAwait(false);
            await s.ExecuteAsync("UPDATE mdm.app_role SET name = @n, description = @d WHERE id = @id", new { n = request.Name, d = request.Description, id = existing }, cancellationToken).ConfigureAwait(false);
            id = existing;
        }
        else
        {
            if (await s.ScalarAsync<long?>("SELECT id FROM mdm.app_role WHERE code = @c", new { c = request.Code.Trim() }, cancellationToken).ConfigureAwait(false) is not null)
            {
                throw AppException.Invalid("code", "Role code is taken.");
            }

            id = await s.InsertReturningIdAsync("INSERT INTO mdm.app_role (code, name, description, is_system) VALUES (@c, @n, @d, @sys)", "id", new { c = request.Code.Trim(), n = request.Name, d = request.Description, sys = false }, cancellationToken).ConfigureAwait(false);
        }

        var wanted = request.Permissions.ToHashSet(StringComparer.Ordinal);
        foreach (var g in before.Where(g => !wanted.Contains(g.PermissionCode)))
        {
            await s.ExecuteAsync("DELETE FROM mdm.role_permission WHERE role_id = @r AND permission_code = @p", new { r = id, p = g.PermissionCode }, cancellationToken).ConfigureAwait(false);
        }

        foreach (var p in wanted.Where(p => before.All(g => g.PermissionCode != p)))
        {
            await s.ExecuteAsync("INSERT INTO mdm.role_permission (role_id, permission_code, origin) VALUES (@r, @p, 'ADMIN')", new { r = id, p }, cancellationToken).ConfigureAwait(false);
        }

        audit.Record(request.Id is null ? "ROLE_CREATED" : "ROLE_UPDATED", "role", id.ToString(CultureInfo.InvariantCulture), before.Select(b => b.PermissionCode), request);
        return id;
    }

    public async Task<bool> Handle(DeleteRole request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var role = await s.QuerySingleOrDefaultAsync<RoleRow>("SELECT r.id, r.code, r.name, r.description, r.is_system, (SELECT COUNT(*) FROM mdm.user_role ur WHERE ur.role_id = r.id) AS users FROM mdm.app_role r WHERE r.id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Role");
        if (role.IsSystem)
        {
            throw AppException.Conflict("system_role", "System roles cannot be deleted.");
        }

        if (role.Users > 0)
        {
            throw AppException.Conflict("role_in_use", "Remove the role from its users first.");
        }

        await s.ExecuteAsync("DELETE FROM mdm.role_permission WHERE role_id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync("DELETE FROM mdm.app_role WHERE id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false);
        audit.Record("ROLE_DELETED", "role", request.Id.ToString(CultureInfo.InvariantCulture), before: role);
        return true;
    }

    public async Task<IReadOnlyList<PermissionDto>> Handle(ListPermissions request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<PermissionDto>("SELECT code, description, category FROM mdm.app_permission ORDER BY category, code", null, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<SettingDto>> Handle(ListSettings request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<SettingDto>("SELECT setting_key, setting_value, value_type, description, updated_by, updated_at_utc FROM mdm.app_setting ORDER BY setting_key", null, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> Handle(UpdateSetting request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var current = await s.QuerySingleOrDefaultAsync<SettingDto>("SELECT setting_key, setting_value, value_type, description, updated_by, updated_at_utc FROM mdm.app_setting WHERE setting_key = @k", new { k = request.Key }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Setting");
        var ok = current.ValueType switch
        {
            "INT" => int.TryParse(request.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            "DECIMAL" => decimal.TryParse(request.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out _),
            "BOOL" => bool.TryParse(request.Value, out _),
            _ => request.Value.Length <= 2000,
        };
        if (request.Key == "display.time_zone")
        {
            ok = TimeZoneInfo.TryFindSystemTimeZoneById(request.Value, out _);
        }

        if (!ok)
        {
            throw AppException.Invalid("value", $"Not a valid {current.ValueType} value.");
        }

        await s.ExecuteAsync("UPDATE mdm.app_setting SET setting_value = @v, updated_by = @by, updated_at_utc = @now WHERE setting_key = @k", new { v = request.Value, by = me.Username, now = this.Now, k = request.Key }, cancellationToken).ConfigureAwait(false);
        settings.Invalidate();
        audit.Record("SETTING_CHANGED", "app_setting", request.Key, new { current.SettingValue }, new { request.Value });
        return true;
    }

    public async Task<IReadOnlyList<RetentionDto>> Handle(ListRetention request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<RetentionDto>("SELECT table_name, keep_days, partition_grain, archive_before_drop, is_enabled, updated_by, updated_at_utc FROM mdm.retention_policy ORDER BY table_name", null, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> Handle(UpdateRetention request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var n = await s.ExecuteAsync(
            "UPDATE mdm.retention_policy SET keep_days = @k, is_enabled = @e, archive_before_drop = @a, updated_by = @by, updated_at_utc = @now WHERE table_name = @t",
            new { k = request.KeepDays, e = request.IsEnabled, a = true, by = me.Username, now = this.Now, t = request.Table }, cancellationToken).ConfigureAwait(false);
        if (n == 0)
        {
            throw AppException.NotFound("Retention policy");
        }

        audit.Record("RETENTION_CHANGED", "retention_policy", request.Table, after: request);
        return true;
    }

    public async Task<Paged<JobRunDto>> Handle(ListJobRuns request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await Sql.PageAsync<JobRunDto>(s, "id, job_name, worker_id, started_at_utc, finished_at_utc, status, items_processed, error_text", "FROM mdm.job_run WHERE (@j IS NULL OR job_name = @j)", "started_at_utc DESC, id DESC", new Dictionary<string, object?> { ["j"] = TypedNull.Of(request.JobName) }, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<InterfaceDto>> Handle(ListInterfaces request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<InterfaceDto>(
            "SELECT d.code, d.name, d.direction, d.source_name, d.target_name, d.protocol, d.is_active, " +
            "(SELECT COUNT(*) FROM mdm.interface_message m WHERE m.interface_code = d.code AND m.created_at_utc >= @since) AS last24h, " +
            "(SELECT COUNT(*) FROM mdm.interface_message m WHERE m.interface_code = d.code AND m.created_at_utc >= @since AND m.outcome IN ('REJECTED', 'FAILED', 'DEAD')) AS failed24h " +
            "FROM mdm.interface_def d ORDER BY d.code",
            new { since = this.Now.AddDays(-1) }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Paged<InterfaceMessageDto>> Handle(ListInterfaceMessages request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await Sql.PageAsync<InterfaceMessageDto>(
            s, "id, interface_code, message_ref, corr_id, direction, outcome, entity_type, entity_ref, error_text, actor, created_at_utc",
            "FROM mdm.interface_message WHERE (@i IS NULL OR interface_code = @i) AND (@o IS NULL OR outcome = @o) AND (@c IS NULL OR corr_id = @c) AND (@q IS NULL OR LOWER(message_ref) LIKE @q)",
            "created_at_utc DESC, id DESC", new Dictionary<string, object?> { ["i"] = TypedNull.Of(request.InterfaceCode), ["o"] = TypedNull.Of(request.Outcome), ["c"] = TypedNull.Of(request.CorrId), ["q"] = TypedNull.Of(request.Like) }, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Paged<AuditDto>> Handle(SearchAudit request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var page = await Sql.PageAsync<AuditDto>(
            s, "id, occurred_at_utc, username, role_codes, action, entity_type, entity_id, before_data, after_data, note, client_ip, corr_id, chain_id, chain_seq, prev_hash, row_hash",
            "FROM mdm.audit_log WHERE (@u IS NULL OR username = @u) AND (@a IS NULL OR action = @a) AND (@e IS NULL OR entity_type = @e) AND (@id IS NULL OR entity_id = @id) AND (@f IS NULL OR occurred_at_utc >= @f) AND (@t IS NULL OR occurred_at_utc < @t)",
            "occurred_at_utc DESC, id DESC",
            new Dictionary<string, object?> { ["u"] = TypedNull.Of(request.Username), ["a"] = TypedNull.Of(request.Action), ["e"] = TypedNull.Of(request.EntityType), ["id"] = TypedNull.Of(request.EntityId), ["f"] = TypedNull.Of(request.FromUtc), ["t"] = TypedNull.Of(request.ToUtc) }, request, cancellationToken).ConfigureAwait(false);
        return me.Has(Perm.PiiView) ? page : page with { Items = page.Items.Select(a => a with { ClientIp = null }).ToList() };
    }

    public async Task<IReadOnlyList<AuditDto>> Handle(ExportAudit request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var like = string.IsNullOrWhiteSpace(request.Q) ? null : "%" + request.Q.Trim().ToLowerInvariant().Replace("%", string.Empty, StringComparison.Ordinal) + "%";
        var rows = await s.QueryAsync<AuditDto>(
            "SELECT id, occurred_at_utc, username, role_codes, action, entity_type, entity_id, before_data, after_data, note, client_ip, corr_id, chain_id, chain_seq, prev_hash, row_hash " +
            "FROM mdm.audit_log WHERE (@u IS NULL OR username = @u) AND (@a IS NULL OR action = @a) AND (@e IS NULL OR entity_type = @e) AND (@id IS NULL OR entity_id = @id) " +
            "AND (@f IS NULL OR occurred_at_utc >= @f) AND (@t IS NULL OR occurred_at_utc < @t) " +
            "AND (@q IS NULL OR LOWER(username) LIKE @q OR LOWER(action) LIKE @q OR LOWER(entity_type) LIKE @q OR LOWER(entity_id) LIKE @q OR LOWER(note) LIKE @q) " +
            "ORDER BY occurred_at_utc DESC, id DESC",
            new Dictionary<string, object?> { ["u"] = TypedNull.Of(request.Username), ["a"] = TypedNull.Of(request.Action), ["e"] = TypedNull.Of(request.EntityType), ["id"] = TypedNull.Of(request.EntityId), ["f"] = TypedNull.Of(request.FromUtc), ["t"] = TypedNull.Of(request.ToUtc), ["q"] = TypedNull.Of(like) },
            cancellationToken).ConfigureAwait(false);
        return me.Has(Perm.PiiView) ? rows : rows.Select(a => a with { ClientIp = null }).ToList();
    }

    public async Task<AuditVerification> Handle(VerifyAudit request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var rows = await s.QueryAsync<AuditDto>(
            "SELECT id, occurred_at_utc, username, role_codes, action, entity_type, entity_id, before_data, after_data, note, client_ip, corr_id, chain_id, chain_seq, prev_hash, row_hash FROM mdm.audit_log ORDER BY chain_id, chain_seq",
            null, cancellationToken).ConfigureAwait(false);
        var problems = new List<string>();
        foreach (var chain in rows.GroupBy(r => r.ChainId))
        {
            string? prev = null;
            long expected = 1;
            foreach (var r in chain)
            {
                var hash = AuditHash.Compute(new AuditContent(r.ChainId, r.ChainSeq, r.OccurredAtUtc, r.Username, r.Action, r.EntityType, r.EntityId, Canonical(r.BeforeData), Canonical(r.AfterData), r.Note, r.CorrId, r.PrevHash));
                if (r.ChainSeq != expected)
                {
                    problems.Add($"{chain.Key}: sequence {r.ChainSeq} where {expected} was expected (row missing)");
                }

                if (!string.Equals(r.PrevHash, prev, StringComparison.Ordinal))
                {
                    problems.Add($"{chain.Key} #{r.ChainSeq}: previous-hash link broken");
                }

                if (!string.Equals(hash, r.RowHash, StringComparison.Ordinal))
                {
                    problems.Add($"{chain.Key} #{r.ChainSeq}: content does not match its hash (row {r.Id} changed)");
                }

                prev = r.RowHash;
                expected = r.ChainSeq + 1;
            }
        }

        return new AuditVerification(problems.Count == 0, rows.Count, rows.Select(r => r.ChainId).Distinct().Count(), problems.Take(100).ToList(), this.Now);
    }

    /// <summary>JSON columns may come back re-formatted (PostgreSQL jsonb reorders keys), so writer and verifier both hash the canonical form.</summary>
    private static string? Canonical(string? json) => CanonicalJson.From(json);

    private sealed record UserRow(long Id, string Username, string DisplayName, string? Email, string AuthSource, bool IsActive, string Locale, short FailedLoginCount, DateTime? LockedUntilUtc, DateTime? LastLoginUtc, int RowVersion);

    private sealed record UserRoleRow(long UserId, string Code);

    private sealed record RoleRow(long Id, string Code, string Name, string? Description, bool IsSystem, long Users);

    private sealed record GrantRow(long RoleId, string PermissionCode, string Origin);
}
