using System.Security.Cryptography;
using KungFood.Domain.Invitations;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class InvitationsKeptApart
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_repository_call_for_one_household_never_sees_the_invitations_of_another()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var invitations = scope.ServiceProvider.GetRequiredService<IInvitationRepository>();
        var issued = InvitationRules.Issue(
            Guid.NewGuid(),
            seeded.HouseholdA,
            seeded.AccountA,
            DateTimeOffset.UtcNow
        );
        await invitations.AddAsync(
            seeded.HouseholdA,
            issued.Invitation,
            InvitationRules.HashToken(issued.Token)!
        );

        var listedByOwn = await invitations.ListOpenAsync(seeded.HouseholdA, DateTimeOffset.UtcNow);
        var listedByOther = await invitations.ListOpenAsync(
            seeded.HouseholdB,
            DateTimeOffset.UtcNow
        );
        var revokedByOther = await invitations.RevokeAsync(
            seeded.HouseholdB,
            issued.Invitation.Id,
            DateTimeOffset.UtcNow
        );

        await Assert.That(listedByOwn.Select(i => i.Id)).IsEquivalentTo([issued.Invitation.Id]);
        await Assert.That(listedByOther).IsEmpty();
        await Assert.That(revokedByOther).IsFalse();
    }

    [Test]
    public async Task Accepting_by_token_adds_a_member_in_the_invitations_household()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        var issued = InvitationRules.Issue(
            Guid.NewGuid(),
            seeded.HouseholdA,
            seeded.AccountA,
            DateTimeOffset.UtcNow
        );
        var hash = InvitationRules.HashToken(issued.Token)!;

        await using (var scope = services.CreateAsyncScope())
        {
            var invitations = scope.ServiceProvider.GetRequiredService<IInvitationRepository>();
            await invitations.AddAsync(seeded.HouseholdA, issued.Invitation, hash);

            var wrongHash = await invitations.AcceptAsync(
                SHA256.HashData([1, 2, 3]),
                seeded.AccountB,
                DateTimeOffset.UtcNow
            );
            var accepted = await invitations.AcceptAsync(
                hash,
                seeded.AccountB,
                DateTimeOffset.UtcNow
            );
            var again = await invitations.AcceptAsync(hash, seeded.AccountB, DateTimeOffset.UtcNow);

            await Assert.That(wrongHash).IsNull();
            await Assert
                .That(accepted)
                .IsEqualTo(new InvitationAcceptance(seeded.HouseholdA, true));
            await Assert.That(again).IsEqualTo(new InvitationAcceptance(seeded.HouseholdA, false));
        }

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.QueryScalarAsync<string>(
                    admin,
                    "SELECT \"Role\" FROM \"HouseholdMembers\" WHERE \"HouseholdId\" = @household AND \"AccountId\" = @account",
                    ("household", seeded.HouseholdA),
                    ("account", seeded.AccountB)
                )
            )
            .IsEqualTo("Member");
    }
}
