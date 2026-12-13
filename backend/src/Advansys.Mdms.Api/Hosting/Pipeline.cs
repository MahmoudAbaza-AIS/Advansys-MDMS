using System.Text.RegularExpressions;
using Advansys.Data;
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
        return app.UseExceptionHandler(b => b.Run(async ctx =>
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
                problem = new ProblemDetails { Status = app.Status, Title = app.Message, Type = "https://advansys.example/problems/" + app.Code };
                problem.Extensions["code"] = app.Code;
                if (app.Errors.Count > 0)
                {
                    problem.Extensions["errors"] = app.Errors;
                }
            }
            else if (ex is BadHttpRequestException bad)
            {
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
        }));
    }

    /// <summary>Readiness: the database answers within 3 seconds.</summary>
    public static async Task<IResult> ReadyAsync(SqlDb db, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(3));
            await using var s = await db.OpenAsync(cts.Token).ConfigureAwait(false);
            var version = await s.ScalarAsync<string>("SELECT MAX(model_version) FROM mdm.schema_version", null, cts.Token).ConfigureAwait(false);
            return Results.Json(new { status = "Ready", database = "Up", schema = version });
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return Results.Json(new { status = "NotReady", database = "Down", error = ex.GetType().Name }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    [GeneratedRegex("^[A-Za-z0-9._-]+$")]
    private static partial Regex SafeId();
}
