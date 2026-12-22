namespace Advansys.Mdms.Api.Hosting;

/// <summary>Source-generated log messages (structured, no secrets).</summary>
public static partial class Log
{
    /// <summary>Start-up summary.</summary>
    [LoggerMessage(1000, LogLevel.Information, "MDMS API starting: auth mode {Mode}, provider {Provider}, environment {Environment}")]
    public static partial void Starting(ILogger logger, string mode, string provider, string environment);

    /// <summary>No-auth demo warning.</summary>
    [LoggerMessage(1001, LogLevel.Warning, "Authentication is OFF (Mode=None): every request runs as demo user '{User}'. Local demo only.")]
    public static partial void NoAuth(ILogger logger, string user);

    /// <summary>SSO provisioning.</summary>
    [LoggerMessage(1002, LogLevel.Information, "Provisioned SSO user {Username} ({UserId}) without roles")]
    public static partial void Provisioned(ILogger logger, string username, long userId);

    /// <summary>Unhandled error.</summary>
    [LoggerMessage(1003, LogLevel.Error, "Unhandled error")]
    public static partial void Unhandled(ILogger logger, Exception exception);

    /// <summary>An expected refusal (validation, permission, not found, conflict). No stack trace: it is not a fault.</summary>
    [LoggerMessage(1004, LogLevel.Information, "Request refused with {Status} {Code}: {Method} {Path}")]
    public static partial void Refused(ILogger logger, int status, string code, string method, string path);
}
