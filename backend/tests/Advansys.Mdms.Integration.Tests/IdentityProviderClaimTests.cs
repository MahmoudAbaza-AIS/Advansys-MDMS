using System.Security.Claims;
using Advansys.Mdms.Api.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Advansys.Mdms.Integration.Tests;

/// <summary>
/// Decision 22 (Phase F, WP-09): claim mapping for the token shapes of Keycloak, Microsoft Entra ID (v1 and v2 access
/// tokens) and AD FS, using only configuration. Claim sets follow the providers' published token references; they are
/// not tokens from a real tenant (Entra ID and AD FS runtime tests are BLOCKED on test access).
/// No database: these run without the collection fixture.
/// </summary>
public sealed class IdentityProviderClaimTests
{
    private static ClaimsPrincipal Token(params (string Type, string Value)[] claims)
        => new(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)), "Bearer"));

    /// <summary>Settings documented in docs/deployment/identity-providers.md for each provider.</summary>
    private static AuthOptions Keycloak() => new() { Mode = "Oidc" };

    private static AuthOptions Entra() => new() { Mode = "Oidc", UsernameClaim = "preferred_username,upn,unique_name", SubjectClaim = "oid,sub", AdditionalAudiences = "" };

    private static AuthOptions Adfs() => new() { Mode = "Oidc", UsernameClaim = "upn,unique_name,winaccountname", SubjectClaim = "sub,nameid", AdditionalAudiences = "", ValidIssuers = "http://adfs.example.test/adfs/services/trust" };

    [Fact]
    public void Keycloak_defaults_use_preferred_username_and_sub()
    {
        var p = Token(("sub", "f1e2d3c4-0000-4000-8000-000000000001"), ("preferred_username", "ops1"), ("azp", "mdms-web"), ("aud", "account"));
        Assert.Equal("ops1", OidcClaims.Username(p, Keycloak()));
        Assert.Equal("f1e2d3c4-0000-4000-8000-000000000001", OidcClaims.Subject(p, Keycloak()));
    }

    [Fact]
    public void Entra_v2_access_token_maps_preferred_username_and_object_id()
    {
        var p = Token(("oid", "00000000-0000-0000-0000-0000000000aa"), ("sub", "pairwise-subject-per-app"), ("preferred_username", "ops1@contoso.example"), ("tid", "11111111-1111-1111-1111-111111111111"), ("ver", "2.0"));
        Assert.Equal("ops1@contoso.example", OidcClaims.Username(p, Entra()));
        Assert.Equal("00000000-0000-0000-0000-0000000000aa", OidcClaims.Subject(p, Entra()));
    }

    [Fact]
    public void Entra_v1_access_token_falls_back_to_upn()
    {
        var p = Token(("oid", "00000000-0000-0000-0000-0000000000bb"), ("upn", "dqa@contoso.example"), ("unique_name", "dqa@contoso.example"), ("ver", "1.0"));
        Assert.Equal("dqa@contoso.example", OidcClaims.Username(p, Entra()));
        Assert.Equal("00000000-0000-0000-0000-0000000000bb", OidcClaims.Subject(p, Entra()));
    }

    [Fact]
    public void Adfs_access_token_maps_upn_and_sub()
    {
        var p = Token(("upn", "bil@corp.example"), ("unique_name", "CORP\\bil"), ("sub", "adfs-subject-1"), ("appid", "mdms-web"));
        Assert.Equal("bil@corp.example", OidcClaims.Username(p, Adfs()));
        Assert.Equal("adfs-subject-1", OidcClaims.Subject(p, Adfs()));
    }

    [Fact]
    public void Adfs_without_sub_uses_nameid_then_the_name_identifier_claim()
    {
        var withNameId = Token(("upn", "int@corp.example"), ("nameid", "CORP\\int"));
        Assert.Equal("CORP\\int", OidcClaims.Subject(withNameId, Adfs()));
        var mapped = Token(("upn", "int@corp.example"), (ClaimTypes.NameIdentifier, "S-1-5-21-1"));
        Assert.Equal("S-1-5-21-1", OidcClaims.Subject(mapped, Adfs()));
    }

    [Fact]
    public void Missing_user_name_claim_gives_no_user_so_the_request_is_not_authenticated()
    {
        Assert.Null(OidcClaims.Username(Token(("sub", "x"), ("email", "a@b.example")), Keycloak()));
        Assert.Null(OidcClaims.Username(Token(("upn", "  ")), Adfs()));
    }

    [Fact]
    public void Audiences_combine_configured_audience_client_id_and_additional_values()
    {
        Assert.Equal(["advansys-mdms-api", "mdms-web", "account"], OidcClaims.Audiences(new AuthOptions { Mode = "Oidc", ClientId = "mdms-web" }));
        Assert.Equal(["api://mdms", "0f0e0d0c-aaaa-bbbb-cccc-000000000001"], OidcClaims.Audiences(new AuthOptions { Mode = "Oidc", Audience = "api://mdms", ClientId = "0f0e0d0c-aaaa-bbbb-cccc-000000000001", AdditionalAudiences = "" }));
    }

    [Fact]
    public void Issuers_and_audiences_are_comma_separated_and_empty_means_none()
    {
        Assert.Equal(["http://a/adfs/services/trust", "https://b"], OidcClaims.Issuers(new AuthOptions { ValidIssuers = " http://a/adfs/services/trust , https://b " }));
        Assert.Empty(OidcClaims.Issuers(new AuthOptions()));
        Assert.Equal(["advansys-mdms-api"], OidcClaims.Audiences(new AuthOptions { AdditionalAudiences = "" }));
    }

    [Theory]
    [InlineData("Production", true, "refused in Production")]
    [InlineData("Development", false, "requires Mdms:Auth:AllowNoAuthDemo=true")]
    public void No_auth_demo_is_refused_in_production_and_without_the_explicit_allowance(string environment, bool allow, string message)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => AuthGuard.Validate(new AuthOptions { Mode = "None", AllowNoAuthDemo = allow }, new Env(environment)));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void No_auth_demo_starts_in_development_with_the_explicit_allowance()
        => AuthGuard.Validate(new AuthOptions { Mode = "None", AllowNoAuthDemo = true }, new Env("Development"));

    private sealed class Env(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "test";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
