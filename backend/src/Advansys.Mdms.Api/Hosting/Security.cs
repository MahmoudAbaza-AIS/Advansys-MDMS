using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Auth;
using Microsoft.IdentityModel.Tokens;

namespace Advansys.Mdms.Api.Hosting;

/// <summary>Authentication settings (section <c>Mdms:Auth</c>). See docs/technical/configuration-reference.md.</summary>
public sealed class AuthOptions
{
    /// <summary>Gets or sets the mode: Jwt (local users), Oidc (Keycloak/Entra ID/ADFS) or None (local demo only).</summary>
    public string Mode { get; set; } = "Jwt";

    /// <summary>Gets or sets the JWT issuer (Jwt mode).</summary>
    public string Issuer { get; set; } = "advansys-mdms";

    /// <summary>Gets or sets the JWT audience (Jwt mode) or the expected API audience (Oidc mode).</summary>
    public string Audience { get; set; } = "advansys-mdms-api";

    /// <summary>Gets or sets the HMAC-SHA256 signing key, at least 32 bytes (Jwt mode). Secret.</summary>
    public string? SigningKey { get; set; }

    /// <summary>Gets or sets the access-token lifetime in minutes.</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Gets or sets the refresh-token lifetime in hours.</summary>
    public int RefreshTokenHours { get; set; } = 12;

    /// <summary>Gets or sets the OIDC authority (issuer URL).</summary>
    public string? Authority { get; set; }

    /// <summary>Gets or sets the public client id the web application uses.</summary>
    public string? ClientId { get; set; }

    /// <summary>Gets or sets the scopes the web application requests.</summary>
    public string Scopes { get; set; } = "openid profile email";

    /// <summary>Gets or sets a value indicating whether OIDC metadata must use HTTPS (false only for local Keycloak over http).</summary>
    public bool RequireHttpsMetadata { get; set; } = true;

    /// <summary>Gets or sets the claim carrying the user name in OIDC tokens.</summary>
    public string UsernameClaim { get; set; } = "preferred_username";

    /// <summary>Gets or sets the user that every request runs as in None mode (must exist; created by demo seeding).</summary>
    public string DemoUser { get; set; } = "demo";

    /// <summary>Gets or sets a value indicating whether None mode is explicitly allowed (local demo only; refused in Production).</summary>
    public bool AllowNoAuthDemo { get; set; }
}

/// <summary>Validates the authentication configuration at start-up.</summary>
public static class AuthGuard
{
    /// <summary>Throws when the configuration is unsafe for the environment.</summary>
    public static void Validate(AuthOptions o, IHostEnvironment env)
    {
        ArgumentNullException.ThrowIfNull(o);
        ArgumentNullException.ThrowIfNull(env);
        switch (o.Mode)
        {
            case "None":
                if (env.IsProduction())
                {
                    throw new InvalidOperationException("Mdms:Auth:Mode=None is refused in Production. Use Jwt or Oidc.");
                }

                if (!o.AllowNoAuthDemo)
                {
                    throw new InvalidOperationException("Mdms:Auth:Mode=None requires Mdms:Auth:AllowNoAuthDemo=true (deliberate local demo use only).");
                }

                break;
            case "Jwt":
                if (string.IsNullOrEmpty(o.SigningKey) || Encoding.UTF8.GetByteCount(o.SigningKey) < 32)
                {
                    throw new InvalidOperationException("Mdms:Auth:SigningKey must be set (at least 32 bytes) in Jwt mode.");
                }

                break;
            case "Oidc":
                if (string.IsNullOrEmpty(o.Authority) || string.IsNullOrEmpty(o.ClientId))
                {
                    throw new InvalidOperationException("Mdms:Auth:Authority and Mdms:Auth:ClientId are required in Oidc mode.");
                }

                if (env.IsProduction() && !o.RequireHttpsMetadata)
                {
                    throw new InvalidOperationException("Mdms:Auth:RequireHttpsMetadata=false is refused in Production.");
                }

                break;
            default:
                throw new InvalidOperationException($"Unknown Mdms:Auth:Mode '{o.Mode}'. Use Jwt, Oidc or None.");
        }
    }
}

/// <summary>Publishes the auth configuration to the application layer.</summary>
public sealed class AuthInfo(AuthOptions o) : IAuthInfo
{
    /// <inheritdoc/>
    public string Mode => o.Mode;

    /// <inheritdoc/>
    public string? OidcAuthority => o.Mode == "Oidc" ? o.Authority : null;

    /// <inheritdoc/>
    public string? OidcClientId => o.Mode == "Oidc" ? o.ClientId : null;

    /// <inheritdoc/>
    public string? OidcScopes => o.Mode == "Oidc" ? o.Scopes : null;

    /// <inheritdoc/>
    public TimeSpan AccessTokenLifetime => TimeSpan.FromMinutes(o.AccessTokenMinutes);

    /// <inheritdoc/>
    public TimeSpan RefreshTokenLifetime => TimeSpan.FromHours(o.RefreshTokenHours);
}

/// <summary>Issues HMAC-SHA256 access tokens for local sign-in.</summary>
public sealed class JwtTokenIssuer(AuthOptions o, TimeProvider clock) : ITokenIssuer
{
    /// <inheritdoc/>
    public (string Token, DateTime ExpiresAtUtc) Issue(long userId, string username, IReadOnlyList<string> roles)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(o.AccessTokenMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.UniqueName, username),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
        };
        claims.AddRange(roles.Select(r => new Claim("role", r)));
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.SigningKey!));
        var token = new JwtSecurityToken(o.Issuer, o.Audience, claims, now, expires, new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}

/// <summary>The user of the current HTTP request, with effective permissions read from the database.</summary>
public sealed class HttpCurrentUser : ICurrentUser
{
    /// <inheritdoc/>
    public bool IsAuthenticated { get; private set; }

    /// <inheritdoc/>
    public long? UserId { get; private set; }

    /// <inheritdoc/>
    public string Username { get; private set; } = "anonymous";

    /// <inheritdoc/>
    public IReadOnlyList<string> Roles { get; private set; } = [];

    /// <inheritdoc/>
    public IReadOnlySet<string> Permissions { get; private set; } = new HashSet<string>();

    /// <inheritdoc/>
    public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");

    /// <inheritdoc/>
    public string? ClientIp { get; set; }

    internal void SignIn(UserPrincipal p)
    {
        this.IsAuthenticated = true;
        this.UserId = p.UserId;
        this.Username = p.Username;
        this.Roles = p.Roles;
        this.Permissions = p.Permissions;
    }
}

/// <summary>Resolved application user.</summary>
public sealed record UserPrincipal(long UserId, string Username, IReadOnlyList<string> Roles, IReadOnlySet<string> Permissions);

/// <summary>Maps an authenticated principal (local JWT, OIDC token, or the demo user) to an active application user. Cached for 15 seconds.</summary>
public sealed class UserResolver(SqlDb db, AuthOptions options, TimeProvider clock, ILogger<UserResolver> log)
{
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, UserPrincipal? User)> cache = new(StringComparer.Ordinal);

    /// <summary>Resolves the user for a request, or null when the user is unknown or inactive.</summary>
    public async Task<UserPrincipal?> ResolveAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(principal);
        string? key;
        string? subject = null;
        if (options.Mode == "None")
        {
            key = options.DemoUser;
        }
        else if (principal.Identity?.IsAuthenticated != true)
        {
            return null;
        }
        else if (options.Mode == "Jwt")
        {
            key = principal.FindFirst(JwtRegisteredClaimNames.UniqueName)?.Value ?? principal.FindFirst(ClaimTypes.Name)?.Value;
        }
        else
        {
            key = principal.FindFirst(options.UsernameClaim)?.Value;
            subject = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }

        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        if (this.cache.TryGetValue(key, out var hit) && clock.GetUtcNow() - hit.At < TimeSpan.FromSeconds(15))
        {
            return hit.User;
        }

        await using var s = await db.OpenAsync(ct).ConfigureAwait(false);
        var row = await s.QuerySingleOrDefaultAsync<UserRow>("SELECT id, username, auth_source, is_active FROM mdm.app_user WHERE username = @u", new { u = key }, ct).ConfigureAwait(false);
        if (row is null && options.Mode == "Oidc")
        {
            // ASSUMPTION (Q-16): SSO users are provisioned on first sign-in with no roles; an administrator grants roles.
            var id = await s.InsertReturningIdAsync(
                "INSERT INTO mdm.app_user (username, display_name, auth_source, external_subject, is_active, created_at_utc, created_by) VALUES (@u, @n, 'SSO', @sub, @a, @now, 'sso-provisioning')",
                "id",
                new { u = key, n = principal.FindFirst("name")?.Value ?? key, sub = subject, a = true, now = clock.GetUtcNow().UtcDateTime },
                ct).ConfigureAwait(false);
            Log.Provisioned(log, key, id);
            row = new UserRow(id, key, "SSO", true);
        }

        UserPrincipal? user = null;
        if (row is { IsActive: true } && (options.Mode != "Jwt" || row.AuthSource == "LOCAL") && (options.Mode != "Oidc" || row.AuthSource == "SSO"))
        {
            var roles = await s.QueryAsync<string>("SELECT r.code FROM mdm.user_role ur JOIN mdm.app_role r ON r.id = ur.role_id WHERE ur.user_id = @id ORDER BY r.code", new { id = row.Id }, ct).ConfigureAwait(false);
            var perms = await s.QueryAsync<string>("SELECT DISTINCT rp.permission_code FROM mdm.user_role ur JOIN mdm.role_permission rp ON rp.role_id = ur.role_id WHERE ur.user_id = @id", new { id = row.Id }, ct).ConfigureAwait(false);
            user = new UserPrincipal(row.Id, row.Username, roles, perms.ToHashSet(StringComparer.Ordinal));
        }

        this.cache[key] = (clock.GetUtcNow(), user);
        return user;
    }

    /// <summary>Clears the cache (after role or user changes).</summary>
    public void Clear() => this.cache.Clear();

    private sealed record UserRow(long Id, string Username, string AuthSource, bool IsActive);
}
