using System.Text.RegularExpressions;
using Advansys.Mdms.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Advansys.Mdms.Api.Hosting;

/// <summary>Correlation id, user resolution, security headers and problem responses.</summary>
public static partial class Pipeline
{
    /// <summary>Header carrying the correlation id in and out.</summary>
    public const string CorrelationHeader = "X-Correlation-ID";

    /// <summary>Adds correlation id handling, logging scope and the resolved user.</summary>
    public static IApplicationBuilder UseMdmsContext(this IApplicationBuilder app)
    {
        return app.Use(async (ctx, next) =>
        {
            var corr = ctx.Request.Headers[CorrelationHeader].FirstOrDefault();
            if (string.IsNullOrEmpty(corr) || corr.Length > 40 || !SafeId().IsMatch(corr))
            {
                corr = Guid.NewGuid().ToString("N");
            }

            ctx.Items[CorrelationHeader] = corr;
            ctx.Response.Headers[CorrelationHeader] = corr;
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
            ctx.Response.Headers["X-Frame-Options"] = "DENY";
            var user = (HttpCurrentUser)ctx.RequestServices.GetRequiredService<ICurrentUser>();
            user.CorrelationId = corr;
            user.ClientIp = ctx.Connection.RemoteIpAddress?.ToString();
            var resolver = ctx.RequestServices.GetRequiredService<UserResolver>();
            var principal = await resolver.ResolveAsync(ctx.User, ctx.RequestAborted).ConfigureAwait(false);
            if (principal is not null)
            {
                user.SignIn(principal);
            }

            var logger = ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Mdms.Request");
            using (logger.BeginScope(new Dictionary<string, object?> { ["CorrelationId"] = corr, ["User"] = user.Username }))
            {
                await next(ctx).ConfigureAwait(false);
            }
        });
    }

    /// <summary>Maps exceptions to RFC 9457 problem details with a stable <c>code</c>.</summary>
    public static IApplicationBuilder UseMdmsProblems(this IApplicationBuilder app)
    {
        // Every handled exception is logged here once: expected refusals (4xx AppException, unreadable request) at
        // Information with status and code, anything else at Error with the exception. The framework's own
        // "unhandled exception" diagnostic is suppressed, because it logged every 403/404/409 at Error with a stack
        // trace (Phase F, decision 29 logging re-check, 2026-12-21).
        return app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            SuppressDiagnosticsCallback = _ => true,
            ExceptionHandler = async ctx =>
        {
            var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
            var corr = ctx.Items[CorrelationHeader] as string;
            if (corr is not null)
            {
                ctx.Response.Headers[CorrelationHeader] = corr;
            }
            ProblemDetails problem;
            if (ex is AppException app)
            {
                if (app.Status >= 500)
                {
                    Log.Unhandled(ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Mdms.Error"), app);
                }
                else
                {
                    Log.Refused(ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Mdms.Request"), app.Status, app.Code, ctx.Request.Method, ctx.Request.Path);
                }

                problem = new ProblemDetails { Status = app.Status, Title = app.Message, Type = "https://advansys.example/problems/" + app.Code };
                problem.Extensions["code"] = app.Code;
                if (app.Errors.Count > 0)
                {
                    problem.Extensions["errors"] = app.Errors;
                }
            }
            else if (ex is BadHttpRequestException bad)
            {
                Log.Refused(ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Mdms.Request"), 400, "bad_request", ctx.Request.Method, ctx.Request.Path);
                problem = new ProblemDetails { Status = 400, Title = "The request could not be read.", Detail = bad.Message };
                problem.Extensions["code"] = "bad_request";
            }
            else
            {
                Log.Unhandled(ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Mdms.Error"), ex!);
                problem = new ProblemDetails { Status = 500, Title = "Unexpected error. Quote the correlation id to support." };
                problem.Extensions["code"] = "internal";
            }

            problem.Extensions["correlationId"] = corr;
            ctx.Response.StatusCode = problem.Status ?? 500;
            await ctx.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json").ConfigureAwait(false);
        },
        });
    }

    /// <summary>Readiness: 200 when the database answers within 3 seconds, 503 otherwise. The probe lives in Infrastructure (ADR-0009).</summary>
    public static async Task<IResult> ReadyAsync(IReadinessProbe probe, CancellationToken ct)
    {
        var r = await probe.CheckAsync(TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
        return r.Ready
            ? Results.Json(new { status = "Ready", database = "Up", schema = r.SchemaVersion })
            : Results.Json(new { status = "NotReady", database = "Down", error = r.Error }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    [GeneratedRegex("^[A-Za-z0-9._-]+$")]
    private static partial Regex SafeId();
}
