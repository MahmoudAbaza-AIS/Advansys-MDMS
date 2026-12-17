using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Messaging;
using Advansys.Mdms.Domain.Time;
using Advansys.Mdms.Application.Security;

namespace Advansys.Mdms.Application.Features.Auth;

/// <summary>Sign-in mode and identity-provider settings published to the web application.</summary>
public interface IAuthInfo
{
    /// <summary>Gets the mode: Jwt, Oidc or None.</summary>
    string Mode { get; }

    /// <summary>Gets the OIDC authority (issuer URL) in OIDC mode.</summary>
    string? OidcAuthority { get; }

    /// <summary>Gets the OIDC public client id used by the web application.</summary>
    string? OidcClientId { get; }

    /// <summary>Gets the OIDC scopes requested by the web application.</summary>
    string? OidcScopes { get; }

    /// <summary>Gets the access-token lifetime for local JWT sign-in.</summary>
    TimeSpan AccessTokenLifetime { get; }

    /// <summary>Gets the refresh-token lifetime for local JWT sign-in.</summary>
    TimeSpan RefreshTokenLifetime { get; }
}

/// <summary>Issues signed access tokens for local sign-in.</summary>
public interface ITokenIssuer
{
    /// <summary>Issues an access token.</summary>
    (string Token, DateTime ExpiresAtUtc) Issue(long userId, string username, IReadOnlyList<string> roles);
}

/// <summary>Sign-in configuration for the web application (public).</summary>
public sealed record AuthConfig(string Mode, string? Authority, string? ClientId, string? Scopes, bool DemoMode);

/// <summary>Gets the sign-in configuration.</summary>
[AllowAnonymousRequest]
public sealed record GetAuthConfig : IQuery<AuthConfig>;

/// <summary>Tokens returned by login and refresh.</summary>
public sealed record TokenResponse(string AccessToken, DateTime ExpiresAtUtc, string RefreshToken, DateTime RefreshExpiresAtUtc, MeResponse User);

/// <summary>Result of login/refresh. Failures are returned (not thrown) so that failure counters, lockouts,
/// family revocation and their audit records commit.</summary>
public sealed record AuthOutcome(TokenResponse? Tokens, int Status, string? Code, string? Message)
{
    /// <summary>Success.</summary>
    public static AuthOutcome Ok(TokenResponse t) => new(t, 200, null, null);

    /// <summary>Failure.</summary>
    public static AuthOutcome Fail(int status, string code, string message) => new(null, status, code, message);
}

/// <summary>The signed-in user.</summary>
public sealed record MeResponse(long Id, string Username, string DisplayName, string Locale, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions, bool PiiVisible, string AuthMode, string? TimeZone = null);

/// <summary>Local sign-in.</summary>
[AllowAnonymousRequest]
public sealed record Login(string Username, string Password) : ICommand<AuthOutcome>, IValidatable
{
    /// <inheritdoc/>
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Username))
        {
            yield return new("username", "required", "User name is required.");
        }

        if (string.IsNullOrEmpty(this.Password))
        {
            yield return new("password", "required", "Password is required.");
        }
    }
}

/// <summary>Rotates a refresh token.</summary>
[AllowAnonymousRequest]
public sealed record Refresh(string RefreshToken) : ICommand<AuthOutcome>;

/// <summary>Revokes a refresh token.</summary>
[AllowAnonymousRequest]
public sealed record Logout(string? RefreshToken) : ICommand<bool>;

/// <summary>Gets the signed-in user.</summary>
public sealed record GetMe : IQuery<MeResponse>;

/// <summary>Sets the signed-in user's UI locale.</summary>
public sealed record SetMyLocale(string Locale) : ICommand<bool>, IValidatable
{
    /// <summary>Supported UI locales.</summary>
    public static IReadOnlyList<string> Supported { get; } = ["en", "ar", "fr", "zh-Hans", "es", "ur"];

    /// <inheritdoc/>
    public IEnumerable<FieldError> Validate()
    {
        if (!Supported.Contains(this.Locale))
        {
            yield return new("locale", "invalid", "Unsupported locale.");
        }
    }
}

/// <summary>Changes the signed-in user's password (local users only).</summary>
public sealed record ChangePassword(string CurrentPassword, string NewPassword) : ICommand<bool>, IValidatable
{
    /// <inheritdoc/>
    public IEnumerable<FieldError> Validate() => PasswordPolicy.Check("newPassword", this.NewPassword);
}

/// <summary>Password policy (PROPOSED: length 10+, upper, lower, digit).</summary>
public static class PasswordPolicy
{
    /// <summary>Checks a new password.</summary>
    public static IEnumerable<FieldError> Check(string field, string? password)
    {
        if (password is null || password.Length < 10 || !password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit))
        {
            yield return new(field, "weak_password", "At least 10 characters with upper case, lower case and a digit.");
        }
    }
}

internal sealed record UserRow(long Id, string Username, string DisplayName, string Locale, string AuthSource, string? PasswordHash, bool IsActive, short FailedLoginCount, DateTime? LockedUntilUtc);

internal sealed class AuthHandlers(IUnitOfWork uow, ICurrentUser me, IAuthInfo auth, ITokenIssuer issuer, IAuditWriter audit, TimeProvider clock, ISettings settings) :
    IRequestHandler<GetAuthConfig, AuthConfig>,
    IRequestHandler<Login, AuthOutcome>,
    IRequestHandler<Refresh, AuthOutcome>,
    IRequestHandler<Logout, bool>,
    IRequestHandler<GetMe, MeResponse>,
    IRequestHandler<SetMyLocale, bool>,
    IRequestHandler<ChangePassword, bool>
{
    private const int MaxFailures = 5;

    public Task<AuthConfig> Handle(GetAuthConfig request, CancellationToken cancellationToken)
        => Task.FromResult(new AuthConfig(auth.Mode, auth.OidcAuthority, auth.OidcClientId, auth.OidcScopes, auth.Mode == "None"));

    public async Task<AuthOutcome> Handle(Login request, CancellationToken cancellationToken)
    {
        if (auth.Mode != "Jwt")
        {
            throw AppException.Conflict("auth_mode", "Local sign-in is not enabled.");
        }

        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var user = await s.QuerySingleOrDefaultAsync<UserRow>(
            "SELECT id, username, display_name, locale, auth_source, password_hash, is_active, failed_login_count, locked_until_utc FROM mdm.app_user WHERE username = @u",
            new { u = request.Username.Trim() },
            cancellationToken).ConfigureAwait(false);
        if (user is null || !user.IsActive || user.AuthSource != "LOCAL")
        {
            audit.Record("LOGIN_FAILED", "user", null, note: $"user '{request.Username.Trim()}' unknown, inactive or not local");
            return AuthOutcome.Fail(401, "invalid_credentials", "User name or password is wrong.");
        }

        if (user.LockedUntilUtc is { } until && until > now)
        {
            audit.Record("LOGIN_LOCKED", "user", user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return AuthOutcome.Fail(423, "locked", "The account is temporarily locked.");
        }

        if (!PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            var failures = user.FailedLoginCount + 1;
            await s.ExecuteAsync(
                "UPDATE mdm.app_user SET failed_login_count = @f, locked_until_utc = @lock WHERE id = @id",
                new { f = (short)failures, @lock = failures >= MaxFailures ? now.AddMinutes(15) : (DateTime?)null, id = user.Id },
                cancellationToken).ConfigureAwait(false);
            audit.Record("LOGIN_FAILED", "user", user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), note: $"failure {failures}");
            return AuthOutcome.Fail(401, "invalid_credentials", "User name or password is wrong.");
        }

        await s.ExecuteAsync("UPDATE mdm.app_user SET failed_login_count = 0, locked_until_utc = NULL, last_login_utc = @now WHERE id = @id", new { now, id = user.Id }, cancellationToken).ConfigureAwait(false);
        var response = await this.IssueAsync(user, Guid.NewGuid().ToString("N"), now, cancellationToken).ConfigureAwait(false);
        audit.Record("LOGIN", "user", user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return AuthOutcome.Ok(response);
    }

    public async Task<AuthOutcome> Handle(Refresh request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var hash = PasswordHasher.TokenHash(request.RefreshToken ?? string.Empty);
        var token = await s.QuerySingleOrDefaultAsync<TokenRow>(
            "SELECT id, user_id, family_id, expires_at_utc, revoked_at_utc FROM mdm.refresh_token WHERE token_hash = @h", new { h = hash }, cancellationToken).ConfigureAwait(false);
        if (token is null)
        {
            return AuthOutcome.Fail(401, "invalid_token", "Refresh token is not valid.");
        }

        if (token.RevokedAtUtc is not null)
        {
            // Reuse of a rotated token: revoke the whole family (possible theft).
            await s.ExecuteAsync("UPDATE mdm.refresh_token SET revoked_at_utc = @now WHERE family_id = @f AND revoked_at_utc IS NULL", new { now, f = token.FamilyId }, cancellationToken).ConfigureAwait(false);
            audit.Record("TOKEN_REUSE", "user", token.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture), note: "refresh token family revoked");
            return AuthOutcome.Fail(401, "invalid_token", "Refresh token is not valid.");
        }

        if (token.ExpiresAtUtc <= now)
        {
            return AuthOutcome.Fail(401, "invalid_token", "Refresh token has expired.");
        }

        var user = await s.QuerySingleOrDefaultAsync<UserRow>(
            "SELECT id, username, display_name, locale, auth_source, password_hash, is_active, failed_login_count, locked_until_utc FROM mdm.app_user WHERE id = @id", new { id = token.UserId }, cancellationToken).ConfigureAwait(false);
        if (user is null || !user.IsActive)
        {
            return AuthOutcome.Fail(401, "invalid_token", "Refresh token is not valid.");
        }

        var response = await this.IssueAsync(user, token.FamilyId, now, cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync(
            "UPDATE mdm.refresh_token SET revoked_at_utc = @now, replaced_by_hash = @r WHERE id = @id",
            new { now, r = PasswordHasher.TokenHash(response.RefreshToken), id = token.Id },
            cancellationToken).ConfigureAwait(false);
        return AuthOutcome.Ok(response);
    }

    public async Task<bool> Handle(Logout request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            return true;
        }

        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var hash = PasswordHasher.TokenHash(request.RefreshToken);
        var family = await s.ScalarAsync<string>("SELECT family_id FROM mdm.refresh_token WHERE token_hash = @h", new { h = hash }, cancellationToken).ConfigureAwait(false);
        if (family is not null)
        {
            await s.ExecuteAsync("UPDATE mdm.refresh_token SET revoked_at_utc = @now WHERE family_id = @f AND revoked_at_utc IS NULL", new { now, f = family }, cancellationToken).ConfigureAwait(false);
            audit.Record("LOGOUT", "user", me.UserId?.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return true;
    }

    public async Task<MeResponse> Handle(GetMe request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var row = await s.QuerySingleOrDefaultAsync<UserRow>(
            "SELECT id, username, display_name, locale, auth_source, password_hash, is_active, failed_login_count, locked_until_utc FROM mdm.app_user WHERE id = @id", new { id = me.UserId ?? -1 }, cancellationToken).ConfigureAwait(false);
        return new MeResponse(
            row?.Id ?? 0,
            me.Username,
            row?.DisplayName ?? me.Username,
            row?.Locale ?? "en",
            me.Roles,
            me.Permissions.Order(StringComparer.Ordinal).ToList(),
            me.Has(Perm.PiiView),
            auth.Mode,
            await settings.GetAsync("display.time_zone", LocalCalendar.DefaultTimeZoneId, cancellationToken).ConfigureAwait(false));
    }

    public async Task<bool> Handle(SetMyLocale request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync("UPDATE mdm.app_user SET locale = @l WHERE id = @id", new { l = request.Locale, id = me.UserId ?? -1 }, cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<bool> Handle(ChangePassword request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var row = await s.QuerySingleOrDefaultAsync<UserRow>(
            "SELECT id, username, display_name, locale, auth_source, password_hash, is_active, failed_login_count, locked_until_utc FROM mdm.app_user WHERE id = @id", new { id = me.UserId ?? -1 }, cancellationToken).ConfigureAwait(false);
        if (row is null || row.AuthSource != "LOCAL" || !PasswordHasher.Verify(request.CurrentPassword, row.PasswordHash))
        {
            throw AppException.Invalid("currentPassword", "Current password is wrong.");
        }

        await s.ExecuteAsync("UPDATE mdm.app_user SET password_hash = @h, updated_at_utc = @now, updated_by = @by WHERE id = @id", new { h = PasswordHasher.Hash(request.NewPassword), now = clock.GetUtcNow().UtcDateTime, by = me.Username, id = row.Id }, cancellationToken).ConfigureAwait(false);
        audit.Record("PASSWORD_CHANGED", "user", row.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return true;
    }

    private async Task<TokenResponse> IssueAsync(UserRow user, string family, DateTime now, CancellationToken ct)
    {
        var s = await uow.SessionAsync(ct).ConfigureAwait(false);
        var roles = await s.QueryAsync<string>("SELECT r.code FROM mdm.user_role ur JOIN mdm.app_role r ON r.id = ur.role_id WHERE ur.user_id = @id ORDER BY r.code", new { id = user.Id }, ct).ConfigureAwait(false);
        var perms = await s.QueryAsync<string>(
            "SELECT DISTINCT rp.permission_code FROM mdm.user_role ur JOIN mdm.role_permission rp ON rp.role_id = ur.role_id WHERE ur.user_id = @id ORDER BY rp.permission_code", new { id = user.Id }, ct).ConfigureAwait(false);
        var (access, expires) = issuer.Issue(user.Id, user.Username, roles);
        var refresh = PasswordHasher.NewToken();
        var refreshExpires = now.Add(auth.RefreshTokenLifetime);
        await s.ExecuteAsync(
            "INSERT INTO mdm.refresh_token (user_id, token_hash, family_id, issued_at_utc, expires_at_utc, created_ip) VALUES (@u, @h, @f, @now, @exp, @ip)",
            new { u = user.Id, h = PasswordHasher.TokenHash(refresh), f = family, now, exp = refreshExpires, ip = me.ClientIp },
            ct).ConfigureAwait(false);
        return new TokenResponse(access, expires, refresh, refreshExpires, new MeResponse(user.Id, user.Username, user.DisplayName, user.Locale, roles, perms, perms.Contains(Perm.PiiView), auth.Mode, await settings.GetAsync("display.time_zone", LocalCalendar.DefaultTimeZoneId, ct).ConfigureAwait(false)));
    }

    private sealed record TokenRow(long Id, long UserId, string FamilyId, DateTime ExpiresAtUtc, DateTime? RevokedAtUtc);
}
