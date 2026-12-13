using Advansys.Mdms.Application.Features.Auth;
using Advansys.Mdms.Application.Security;
using Advansys.Mdms.Infrastructure.Data;

namespace Advansys.Mdms.Api.Hosting;

/// <summary>
/// <c>Advansys.Mdms.Api create-admin &lt;username&gt;</c>: creates or resets a local administrator (role ADM) for the
/// first sign-in. The password is read from the environment variable MDMS_ADMIN_PASSWORD (never from the command line).
/// </summary>
public static class AdminBootstrap
{
    /// <summary>Runs the command; returns the process exit code.</summary>
    public static async Task<int> RunAsync(string[] args, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(args);
        var username = args.Length > 1 ? args[1].Trim() : string.Empty;
        var password = Environment.GetEnvironmentVariable("MDMS_ADMIN_PASSWORD");
        if (username.Length is 0 or > 64)
        {
            await Console.Error.WriteLineAsync("Usage: create-admin <username>   (password in env MDMS_ADMIN_PASSWORD)").ConfigureAwait(false);
            return 2;
        }

        var weak = PasswordPolicy.Check("password", password).ToList();
        if (weak.Count > 0)
        {
            await Console.Error.WriteLineAsync("MDMS_ADMIN_PASSWORD: " + weak[0].Message).ConfigureAwait(false);
            return 2;
        }

        var db = ProviderRegistry.Create(ProviderRegistry.Read(configuration));
        await using var s = await db.OpenAsync().ConfigureAwait(false);
        await s.BeginAsync().ConfigureAwait(false);
        var now = DateTime.UtcNow;
        var id = await s.ScalarAsync<long?>("SELECT id FROM mdm.app_user WHERE username = @u", new { u = username }).ConfigureAwait(false);
        if (id is null)
        {
            id = await s.InsertReturningIdAsync(
                "INSERT INTO mdm.app_user (username, display_name, auth_source, password_hash, is_active, created_at_utc, created_by) VALUES (@u, @u, 'LOCAL', @h, @t, @now, 'create-admin')",
                "id", new { u = username, h = PasswordHasher.Hash(password!), t = true, now }).ConfigureAwait(false);
        }
        else
        {
            await s.ExecuteAsync(
                "UPDATE mdm.app_user SET password_hash = @h, auth_source = 'LOCAL', is_active = @t, failed_login_count = 0, locked_until_utc = NULL, updated_at_utc = @now, updated_by = 'create-admin' WHERE id = @id",
                new { h = PasswordHasher.Hash(password!), t = true, now, id }).ConfigureAwait(false);
        }

        await s.ExecuteAsync(
            "INSERT INTO mdm.user_role (user_id, role_id) SELECT @id, r.id FROM mdm.app_role r WHERE r.code = 'ADM' AND NOT EXISTS (SELECT 1 FROM mdm.user_role ur WHERE ur.user_id = @id AND ur.role_id = r.id)",
            new { id }).ConfigureAwait(false);
        await s.CommitAsync().ConfigureAwait(false);
        Console.WriteLine($"Administrator '{username}' is ready (role ADM).");
        return 0;
    }
}
