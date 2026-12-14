using System.Security.Cryptography;
using KungFood.Domain.Invitations;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class InvitationsUnderRowLevelSecurity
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
        await invitations.SaveAsync(
            seeded.HouseholdA,
            issued.Invitation,
            InvitationRules.HashOf(issued.Token)!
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
    [HouseholdScoping.RowLevelSecurityOnly]
    public async Task Accepting_by_token_adds_a_member_in_the_invitations_household_and_leaves_no_setting_behind()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        var dataSource = services.GetRequiredService<NpgsqlDataSource>();
        var issued = InvitationRules.Issue(
            Guid.NewGuid(),
            seeded.HouseholdA,
            seeded.AccountA,
            DateTimeOffset.UtcNow
        );
        var hash = InvitationRules.HashOf(issued.Token)!;

        await using (var scope = services.CreateAsyncScope())
        {
            var invitations = scope.ServiceProvider.GetRequiredService<IInvitationRepository>();
            await invitations.SaveAsync(seeded.HouseholdA, issued.Invitation, hash);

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
            await Assert.That(again).IsNull();
        }

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.Scalar<string>(
                    admin,
                    "SELECT \"Role\" FROM \"HouseholdMembers\" WHERE \"HouseholdId\" = @household AND \"AccountId\" = @account",
                    ("household", seeded.HouseholdA),
                    ("account", seeded.AccountB)
                )
            )
            .IsEqualTo("Member");

        await using var connection = await dataSource.OpenConnectionAsync();
        await Assert
            .That(
                await Databases.Scalar<string?>(
                    connection,
                    "SELECT nullif(current_setting('kungfood.invitation_token_hash', true), '')"
                )
            )
            .IsNull();
        await Assert
            .That(
                await Databases.Scalar<string?>(
                    connection,
                    "SELECT nullif(current_setting('kungfood.household_id', true), '')"
                )
            )
            .IsNull();
        await Assert
            .That(await Databases.Scalar<long>(connection, "SELECT count(*) FROM \"Invitations\""))
            .IsEqualTo(0L);
    }

    [Test]
    [HouseholdScoping.RowLevelSecurityOnly]
    public async Task A_token_hash_alone_lets_the_application_find_one_invitation_but_change_nothing()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        var dataSource = services.GetRequiredService<NpgsqlDataSource>();
        var issued = InvitationRules.Issue(
            Guid.NewGuid(),
            seeded.HouseholdA,
            seeded.AccountA,
            DateTimeOffset.UtcNow
        );
        var hash = InvitationRules.HashOf(issued.Token)!;
        await using (var scope = services.CreateAsyncScope())
            await scope
                .ServiceProvider.GetRequiredService<IInvitationRepository>()
                .SaveAsync(seeded.HouseholdA, issued.Invitation, hash);

        await using var connection = await dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var unset = await Databases.Scalar<long>(
            connection,
            "SELECT count(*) FROM \"Invitations\""
        );
        await Databases.Run(
            connection,
            "SELECT set_config('kungfood.invitation_token_hash', @hash, true)",
            ("hash", Convert.ToHexStringLower(SHA256.HashData([9, 9, 9])))
        );
        var wrong = await Databases.Scalar<long>(
            connection,
            "SELECT count(*) FROM \"Invitations\""
        );
        await Databases.Run(
            connection,
            "SELECT set_config('kungfood.invitation_token_hash', @hash, true)",
            ("hash", Convert.ToHexStringLower(hash))
        );
        var right = await Databases.Scalar<long>(
            connection,
            "SELECT count(*) FROM \"Invitations\""
        );
        var updated = await Databases.Run(
            connection,
            "UPDATE \"Invitations\" SET \"RevokedAt\" = now()"
        );
        var deleted = await Databases.Run(connection, "DELETE FROM \"Invitations\"");
        var members = await Databases.Scalar<long>(
            connection,
            "SELECT count(*) FROM \"HouseholdMembers\" WHERE \"HouseholdId\" = @household",
            ("household", seeded.HouseholdA)
        );
        var insert = async () =>
            await Databases.Run(
                connection,
                "INSERT INTO \"HouseholdMembers\" (\"HouseholdId\", \"AccountId\", \"Role\") VALUES (@household, @account, 'Member')",
                ("household", seeded.HouseholdA),
                ("account", seeded.AccountB)
            );

        await Assert.That(unset).IsEqualTo(0L);
        await Assert.That(wrong).IsEqualTo(0L);
        await Assert.That(right).IsEqualTo(1L);
        await Assert.That(updated).IsEqualTo(0);
        await Assert.That(deleted).IsEqualTo(0);
        await Assert.That(members).IsEqualTo(0L);
        await Assert.That(insert).Throws<PostgresException>();
    }
}
