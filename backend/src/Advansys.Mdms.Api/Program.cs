// MDMS API host: REST /api/v1, authentication (Jwt | Oidc | None-demo), problem details, health, OpenAPI + Scalar.
using System.Text;
using Advansys.Mdms.Api.Endpoints;
using Advansys.Mdms.Api.Hosting;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Auth;
using Advansys.Mdms.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
// Runs under the Windows Service Control Manager when started as a service (content root = application directory);
// console, container and IIS hosting are unchanged.
builder.Host.UseWindowsService(o => o.ServiceName = "Advansys MDMS API");
if (args.Length > 0 && args[0] == "create-admin")
{
    return await AdminBootstrap.RunAsync(args, builder.Configuration).ConfigureAwait(false);
}


// Structured JSON logs with scopes (correlation id, user). Secrets are never logged.
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o =>
{
    o.IncludeScopes = true;
    o.UseUtcTimestamp = true;
    o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
});

var auth = new AuthOptions();
builder.Configuration.GetSection("Mdms:Auth").Bind(auth);
AuthGuard.Validate(auth, builder.Environment);

builder.Services.AddMdmsCore(builder.Configuration, "api");
builder.Services.AddSingleton(auth);
builder.Services.AddSingleton<IAuthInfo, AuthInfo>();
builder.Services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
builder.Services.AddSingleton<UserResolver>();
builder.Services.AddScoped<HttpCurrentUser>();
builder.Services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<HttpCurrentUser>());
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);

var authn = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme);
if (auth.Mode == "Jwt")
{
    authn.AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = auth.Issuer,
            ValidAudience = auth.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(auth.SigningKey!)),
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
}
else if (auth.Mode == "Oidc")
{
    authn.AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.Authority = auth.Authority;
        o.RequireHttpsMetadata = auth.RequireHttpsMetadata;
        if (!string.IsNullOrWhiteSpace(auth.MetadataAddress))
        {
            o.MetadataAddress = auth.MetadataAddress;
        }

        o.TokenValidationParameters = new TokenValidationParameters
        {
            // Configured audience, client id and AdditionalAudiences (Keycloak adds "account" by default). The issuer comes
            // from the metadata; ValidIssuers adds others (AD FS access tokens use http://<host>/adfs/services/trust).
            ValidAudiences = OidcClaims.Audiences(auth),
            ValidIssuers = OidcClaims.Issuers(auth) is { Length: > 0 } issuers ? issuers : null,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
}
else
{
    authn.AddJwtBearer();
}

builder.Services.AddAuthorization();

var origins = builder.Configuration.GetSection("Mdms:Cors:Origins").Get<string[]>() ?? [];
if (origins.Length > 0)
{
    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().WithExposedHeaders(Pipeline.CorrelationHeader)));
}

var apiDocsEnabled = builder.Configuration.GetValue("ApiDocs:Enabled", false);
if (apiDocsEnabled)
{
    builder.Services.AddOpenApi("v1", options => options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "Advansys MDMS API";
        document.Info.Version = "v1";
        document.Info.Description = "Meter Data Management System REST API. Bearer token required except /api/v1/auth/config, /login, /refresh and health. Errors are RFC 9457 problem details with a stable `code`.";
        return Task.CompletedTask;
    }));
}

var app = builder.Build();
Log.Starting(app.Logger, auth.Mode, app.Services.GetRequiredService<Advansys.Mdms.Infrastructure.Data.DatabaseOptions>().Provider, app.Environment.EnvironmentName);
if (auth.Mode == "None")
{
    Log.NoAuth(app.Logger, auth.DemoUser);
}

app.UseMdmsProblems();
if (origins.Length > 0)
{
    app.UseCors();
}

app.UseAuthentication();
app.UseMdmsContext();

app.MapGet("/health/live", () => Results.Text("Healthy", "text/plain"))
   .WithName("HealthLive").WithTags("Health").WithSummary("Liveness probe")
   .WithDescription("200 while the process runs. Does not check the database.");
app.MapGet("/health/ready", (Advansys.Mdms.Application.Common.IReadinessProbe probe, CancellationToken ct) => Pipeline.ReadyAsync(probe, ct))
   .WithName("HealthReady").WithTags("Health").WithSummary("Readiness probe")
   .WithDescription("200 when the database answers within 3 seconds; 503 otherwise.");
app.MapMdmsApi();

if (apiDocsEnabled)
{
    app.MapOpenApi("/openapi/{documentName}.json");
    app.MapScalarApiReference("/docs", options => options
        .WithTitle("Advansys MDMS API")
        .WithTheme(ScalarTheme.Mars)
        .WithOpenApiRoutePattern("/openapi/{documentName}.json"));
}

// Optional: serve the built web application (frontend/dist copied to wwwroot) for single-host IIS deployments.
if (Directory.Exists(Path.Combine(app.Environment.ContentRootPath, "wwwroot")))
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
    app.MapFallbackToFile("index.html").Add(b => ((RouteEndpointBuilder)b).Order = int.MaxValue);
}

await app.RunAsync().ConfigureAwait(false);
return 0;

/// <summary>Entry point; public so integration tests can host the API with WebApplicationFactory.</summary>
public partial class Program;
