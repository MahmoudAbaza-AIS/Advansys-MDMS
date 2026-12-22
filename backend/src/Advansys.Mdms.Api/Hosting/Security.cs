using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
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

    /// <summary>
    /// Gets or sets the claims carrying the user name in OIDC tokens, comma-separated, first present wins.
    /// Keycloak and Entra ID v2: <c>preferred_username</c>; Entra ID v1 and AD FS: <c>upn</c> or <c>unique_name</c>.
    /// </summary>
    public string UsernameClaim { get; set; } = "preferred_username";

    /// <summary>
    /// Gets or sets the claims carrying the stable external subject, comma-separated, first present wins.
    /// Keycloak: <c>sub</c>; Entra ID: <c>oid</c> (object id, stable across applications) or <c>sub</c>; AD FS: <c>sub</c> or <c>nameid</c>.
    /// </summary>
    public string SubjectClaim { get; set; } = "sub,oid";

    /// <summary>Gets or sets the OIDC metadata document URL when it is not under the authority (optional).</summary>
    public string? MetadataAddress { get; set; }

    /// <summary>
    /// Gets or sets further accepted token issuers, comma-separated (optional). AD FS access tokens carry
    /// <c>http://&lt;host&gt;/adfs/services/trust</c>, which differs from the authority URL.
    /// </summary>
    public string ValidIssuers { get; set; } = string.Empty;

    /// <summary>Gets or sets audiences accepted besides <see cref="Audience"/> and <see cref="ClientId"/>. Comma-separated; empty for none. Keycloak adds <c>account</c>.</summary>
    public string AdditionalAudiences { get; set; } = "account";

    /// <summary>Gets or sets the user that every request runs as in None mode (must exist; created by demo seeding).</summary>
    public string DemoUser { get; set; } = "demo";

    /// <summary>Gets or sets a value indicating whether None mode is explicitly allowed (local demo only; refused in Production).</summary>
    public bool AllowNoAuthDemo { get; set; }
}

/// <summary>Maps OIDC token claims to the user name and external subject (Keycloak, Entra ID, AD FS). Pure, unit-tested.</summary>
public static class OidcClaims
{
    /// <summary>First non-empty value of the comma-separated claim types, in order.</summary>
    public static string? First(ClaimsPrincipal principal, string claimTypes)
    {
        ArgumentNullException.ThrowIfNull(principal);
        foreach (var type in (claimTypes ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var value = principal.FindFirst(type)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>The user name used to find the application user.</summary>
    public static string? Username(ClaimsPrincipal principal, AuthOptions options) => First(principal, options?.UsernameClaim ?? string.Empty);

    /// <summary>The external subject stored for an SSO user; falls back to the name identifier claim.</summary>
    public static string? Subject(ClaimsPrincipal principal, AuthOptions options)
        => First(principal, options?.SubjectClaim ?? string.Empty) ?? principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    /// <summary>Issuers accepted in addition to the metadata issuer.</summary>
    public static string[] Issuers(AuthOptions options) => List(options?.ValidIssuers);

    private static string[] List(string? csv) => (csv ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Audiences accepted for OIDC access tokens.</summary>
    public static string[] Audiences(AuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new[] { options.Audience, options.ClientId }.Concat(List(options.AdditionalAudiences)).Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a!).Distinct(StringComparer.Ordinal).ToArray();
    }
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
public sealed class UserResolver(IUserDirectory directory, AuthOptions options, TimeProvider clock, ILogger<UserResolver> log)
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
            key = OidcClaims.Username(principal, options);
            subject = OidcClaims.Subject(principal, options);
        }

        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        if (this.cache.TryGetValue(key, out var hit) && clock.GetUtcNow() - hit.At < TimeSpan.FromSeconds(15))
        {
            return hit.User;
        }

        var row = await directory.FindAsync(key, ct).ConfigureAwait(false);
        if (row is null && options.Mode == "Oidc")
        {
            // ASSUMPTION (Q-16): SSO users are provisioned on first sign-in with no roles; an administrator grants roles.
            row = await directory.ProvisionSsoAsync(key, principal.FindFirst("name")?.Value ?? key, subject, clock.GetUtcNow().UtcDateTime, ct).ConfigureAwait(false);
            Log.Provisioned(log, key, row.Id);
        }

        UserPrincipal? user = null;
        if (row is { IsActive: true } && (options.Mode != "Jwt" || row.AuthSource == "LOCAL") && (options.Mode != "Oidc" || row.AuthSource == "SSO"))
        {
            var grants = await directory.GrantsAsync(row.Id, ct).ConfigureAwait(false);
            user = new UserPrincipal(row.Id, row.Username, grants.Roles, grants.Permissions);
        }

        this.cache[key] = (clock.GetUtcNow(), user);
        return user;
    }

    /// <summary>Clears the cache (after role or user changes).</summary>
    public void Clear() => this.cache.Clear();

}
