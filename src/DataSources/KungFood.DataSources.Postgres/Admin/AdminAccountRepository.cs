using KungFood.Domain.Admin;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal sealed class AdminAccountRepository(KungFoodDbContext db) : IAdminAccountRepository
{
    /// <summary>Lists accounts with their households, across every household (ADR 0134).</summary>
    public async Task<AdminAccountPage> ListAsync(
        string search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    )
    {
        var matching = db.Accounts.AsNoTracking();
        if (search.Length > 0)
        {
            var pattern = $"%{EscapeLikePattern(search)}%";
            matching = matching.Where(a =>
                EF.Functions.ILike(a.Email, pattern, "\\")
                || EF.Functions.ILike(a.DisplayName, pattern, "\\")
            );
        }

        var total = await matching.CountAsync(cancellationToken);
        var accounts = await matching
            .OrderBy(a => a.CreatedAt == null)
            .ThenByDescending(a => a.CreatedAt)
            .ThenBy(a => a.Email)
            .ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new
            {
                a.Id,
                a.Email,
                a.DisplayName,
                a.CreatedAt,
                a.LastSignInAt,
                HasPasskey = a.Passkeys.Any(),
                HasPassword = db.AccountPasswords.Any(p => p.AccountId == a.Id),
                HasGoogle = a.ExternalLogins.Any(l => l.Provider == GoogleProvider),
                IsInstanceAdmin = db.InstanceAdmins.Any(i => i.AccountId == a.Id),
                IsDisabled = a.DisabledAt != null,
            })
            .ToListAsync(cancellationToken);

        var ids = accounts.Select(a => a.Id).ToList();
        var memberships = await (
            from m in db.HouseholdMembers.IgnoreQueryFilters().AsNoTracking()
            join h in db.Households.IgnoreQueryFilters().AsNoTracking() on m.HouseholdId equals h.Id
            where ids.Contains(m.AccountId)
            select new
            {
                m.AccountId,
                h.Id,
                h.Name,
                m.Role,
            }
        ).ToListAsync(cancellationToken);
        var households = memberships
            .GroupBy(m => m.AccountId)
            .ToDictionary(
                g => g.Key,
                g =>
                    (IReadOnlyList<AdminAccountHousehold>)
                        [
                            .. g.OrderBy(m => m.Role)
                                .ThenBy(m => m.Name)
                                .ThenBy(m => m.Id)
                                .Select(m => new AdminAccountHousehold(m.Id, m.Name, m.Role)),
                        ]
            );

        return new AdminAccountPage(
            [
                .. accounts.Select(a => new AdminAccount(
                    a.Id,
                    a.Email,
                    a.DisplayName,
                    a.CreatedAt,
                    a.LastSignInAt,
                    ListSignInMethods(a.HasPasskey, a.HasPassword, a.HasGoogle),
                    households.GetValueOrDefault(a.Id, []),
                    a.IsInstanceAdmin,
                    a.IsDisabled
                )),
            ],
            total,
            page,
            pageSize
        );
    }

    private const string GoogleProvider = "google";

    private static string EscapeLikePattern(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static IReadOnlyList<SignInMethod> ListSignInMethods(
        bool passkey,
        bool password,
        bool google
    ) =>
        [
            .. passkey ? [SignInMethod.Passkey] : Array.Empty<SignInMethod>(),
            .. password ? [SignInMethod.Password] : Array.Empty<SignInMethod>(),
            .. google ? [SignInMethod.Google] : Array.Empty<SignInMethod>(),
        ];
}
