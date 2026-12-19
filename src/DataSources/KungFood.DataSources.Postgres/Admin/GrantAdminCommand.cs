using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.Postgres.Admin;

/// <summary>
/// The migrator's <c>grant-admin &lt;email&gt;</c>: makes an existing account an instance admin from outside the API, for when every admin has lost access.
/// Database access is the proof of authority. Writes one line to the output and returns the exit code.
/// </summary>
public static class GrantAdminCommand
{
    public static async Task<int> GrantAdminAsync(
        this IHost host,
        string email,
        TextWriter output,
        CancellationToken cancellationToken = default
    )
    {
        email = email.Trim();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KungFoodDbContext>();

        var account = await db
            .Accounts.AsNoTracking()
            .Where(a => a.Email == email)
            .Select(a => new { a.Id })
            .FirstOrDefaultAsync(cancellationToken);
        if (account is null)
        {
            await output.WriteLineAsync($"No account uses {email}.");
            return 1;
        }

        var granted = await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "InstanceAdmins" ("AccountId", "GrantedBy", "GrantedAt")
            VALUES ({account.Id}, NULL, now())
            ON CONFLICT ("AccountId") DO NOTHING
            """,
            cancellationToken
        );
        await output.WriteLineAsync(
            granted == 0
                ? $"{email} is already an instance admin."
                : $"{email} is now an instance admin."
        );
        return 0;
    }
}
