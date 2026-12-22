using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.CookbookActivity;
using KungFood.Application.Cookbooks;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Application.RecipeComments;
using KungFood.Application.Recipes;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Accounts;
using KungFood.Domain.Admin;
using KungFood.Domain.CookbookActivity;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Domain.RecipeComments;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Admin;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Deleting an account; scenario numbers are issue 464.</summary>
[NotInParallel("instance-admins")]
public class DeletingAnAccount
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task One_Ben_the_only_member_of_his_household_is_deleted_with_it_and_both_are_recorded()
    {
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var email = await GetEmailAsync(ben.AccountId);
        var household = ben.Caller.HouseholdId;
        var name = await GetHouseholdNameAsync(ben.Caller);

        var result = await Delete(ben.AccountId, ben.AccountId, email);
        await Eventually.MustHoldAsync(
            async () => await CountAsync("Households", "Id", household) == 0,
            "the household to be deleted"
        );

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(await CountAsync("Accounts", "Id", ben.AccountId)).IsEqualTo(0);
        var account = (
            await ListAdminActionsAsync(ben.AccountId, AdminActionKind.AccountDeleted)
        ).Single();
        await Assert.That(account.AdminAccountId).IsEqualTo(ben.AccountId);
        await Assert.That(account.AdminEmail).IsEqualTo(email);
        await Assert.That(account.TargetKind).IsEqualTo(AdminTargetKind.Account);
        await Assert.That(account.TargetId).IsEqualTo(ben.AccountId);
        await Assert.That(account.TargetName).IsEqualTo(email);
        await Assert.That(account.Details).IsEqualTo("1 household deleted");
        await Assert.That(account.At).IsEqualTo(Noon);
        var household_ = (
            await ListAdminActionsAsync(household, AdminActionKind.HouseholdDeleted)
        ).Single();
        await Assert.That(household_.AdminAccountId).IsEqualTo(ben.AccountId);
        await Assert.That(household_.AdminEmail).IsEqualTo(email);
        await Assert.That(household_.TargetName).IsEqualTo(name);
        await Assert
            .That(await ListAdminActionsAsync(household, AdminActionKind.HouseholdSuspended))
            .IsEmpty();
    }

    [Test]
    public async Task One_The_household_going_with_the_account_is_suspended_and_marked_deleting_before_the_job_runs()
    {
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var email = await GetEmailAsync(ben.AccountId);
        var household = ben.Caller.HouseholdId;
        App.Clock.Set(Noon);

        var (result, jobs) = await App.UsePortAsync<IServiceProvider, (Result, OutgoingMessages)>(
            services =>
                AdminHandlers.Handle(
                    CreateOwnDeletion(ben.AccountId, email),
                    services.GetRequiredService<IAccountDeletionRepository>(),
                    App.Clock,
                    CancellationToken.None
                )
        );

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(await GetSuspendedAtAsync(household)).IsEqualTo(Noon);
        await Assert.That(await IsBeingDeletedAsync(household)).IsTrue();
        var job = (PurgeHousehold)jobs.Single();
        await Assert.That(job.HouseholdId).IsEqualTo(household);
        await Assert.That(job.AdminEmail).IsEqualTo(email);
        await App.Send(job);
    }

    [Test]
    public async Task One_Two_households_are_counted_in_the_plural_and_a_household_already_suspended_keeps_its_time()
    {
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var other = await RegisteredAccount.RegisterAsync(App, "Dee");
        var admin = await App.RegisterAccountAsync(AccountScenes.CreateEmail("ana"), "Ana");
        await App.Send<Result>(new SuspendHousehold(admin, ben.Caller.HouseholdId));
        var suspendedAt = await GetSuspendedAtAsync(ben.Caller.HouseholdId);
        var second = await AddOnlyHouseholdAsync(ben.AccountId);
        var email = await GetEmailAsync(ben.AccountId);

        await Delete(admin, ben.AccountId, email);
        await Eventually.MustHoldAsync(
            async () =>
                await CountAsync("Households", "Id", ben.Caller.HouseholdId)
                    + await CountAsync("Households", "Id", second)
                == 0,
            "both households to be deleted"
        );

        var entry = (
            await ListAdminActionsAsync(ben.AccountId, AdminActionKind.AccountDeleted)
        ).Single();
        await Assert.That(entry.Details).IsEqualTo("2 households deleted");
        await Assert.That(entry.AdminAccountId).IsEqualTo(admin);
        await Assert.That(suspendedAt).IsNotNull();
        await Assert.That(await CountAsync("Accounts", "Id", other.AccountId)).IsEqualTo(1);
    }

    [Test]
    public async Task One_An_account_with_no_household_to_delete_records_no_details()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        await ben.JoinAsync(App, sam);
        await LeaveOwnHouseholdAsync(ben);
        var email = await GetEmailAsync(ben.AccountId);

        await Delete(ben.AccountId, ben.AccountId, email);

        await Assert
            .That(
                (await ListAdminActionsAsync(ben.AccountId, AdminActionKind.AccountDeleted))
                    .Single()
                    .Details
            )
            .IsNull();
    }

    [Test]
    public async Task Two_The_only_owner_leaving_makes_the_member_who_joined_earliest_the_owner()
    {
        var (ben, cy, dee) = await RegisterTwoJoinersAsync();

        await Delete(ben.AccountId, ben.AccountId, await GetEmailAsync(ben.AccountId));

        var roles = await GetMemberRolesAsync(dee, ben.Caller.HouseholdId);
        await Assert.That(roles.Keys).IsEquivalentTo([cy.AccountId, dee.AccountId]);
        await Assert.That(roles[dee.AccountId]).IsEqualTo(HouseholdRole.Owner);
        await Assert.That(roles[cy.AccountId]).IsEqualTo(HouseholdRole.Member);
        await Assert
            .That(await CountAsync("Households", "Id", ben.Caller.HouseholdId))
            .IsEqualTo(1);
        await Assert.That(await IsBeingDeletedAsync(ben.Caller.HouseholdId)).IsFalse();
    }

    [Test]
    public async Task Two_A_member_from_before_joining_was_kept_counts_as_the_earliest()
    {
        var (ben, cy, dee) = await RegisterTwoJoinersAsync();
        await SetJoinedAtAsync(ben.Caller.HouseholdId, cy.AccountId, null);

        await Delete(ben.AccountId, ben.AccountId, await GetEmailAsync(ben.AccountId));

        await Assert
            .That((await GetMemberRolesAsync(dee, ben.Caller.HouseholdId))[cy.AccountId])
            .IsEqualTo(HouseholdRole.Owner);
    }

    [Test]
    public async Task Two_The_same_joining_time_goes_by_the_accounts_creation_time_and_then_by_id()
    {
        var (ben, cy, dee) = await RegisterTwoJoinersAsync();
        var household = ben.Caller.HouseholdId;
        await SetJoinedAtAsync(household, cy.AccountId, Noon.AddDays(-1));
        await SetJoinedAtAsync(household, dee.AccountId, Noon.AddDays(-1));
        await SetCreatedAtAsync(cy.AccountId, Noon.AddDays(-30));
        await SetCreatedAtAsync(dee.AccountId, Noon.AddDays(-60));

        await Delete(ben.AccountId, ben.AccountId, await GetEmailAsync(ben.AccountId));

        await Assert
            .That((await GetMemberRolesAsync(dee, ben.Caller.HouseholdId))[dee.AccountId])
            .IsEqualTo(HouseholdRole.Owner);
        await Assert
            .That((await GetMemberRolesAsync(dee, ben.Caller.HouseholdId))[cy.AccountId])
            .IsEqualTo(HouseholdRole.Member);
    }

    [Test]
    public async Task Two_With_nothing_else_to_tell_them_apart_the_lower_account_id_is_the_owner()
    {
        var (ben, cy, dee) = await RegisterTwoJoinersAsync();
        var household = ben.Caller.HouseholdId;
        await SetJoinedAtAsync(household, cy.AccountId, null);
        await SetJoinedAtAsync(household, dee.AccountId, null);
        await SetCreatedAtAsync(cy.AccountId, null);
        await SetCreatedAtAsync(dee.AccountId, null);
        var lower = cy.AccountId.CompareTo(dee.AccountId) < 0 ? cy : dee;

        await Delete(ben.AccountId, ben.AccountId, await GetEmailAsync(ben.AccountId));

        await Assert
            .That((await GetMemberRolesAsync(dee, ben.Caller.HouseholdId))[lower.AccountId])
            .IsEqualTo(HouseholdRole.Owner);
    }

    [Test]
    public async Task Two_A_member_leaves_and_an_owner_who_is_not_the_only_one_leaves_without_changing_roles()
    {
        var (ben, cy, dee) = await RegisterTwoJoinersAsync();
        await App.Send<Result<Household>>(new MakeOwner(ben.Caller, cy.AccountId));

        await Delete(dee.AccountId, dee.AccountId, await GetEmailAsync(dee.AccountId));
        await Delete(ben.AccountId, ben.AccountId, await GetEmailAsync(ben.AccountId));

        var roles = await GetMemberRolesAsync(cy, ben.Caller.HouseholdId);
        await Assert.That(roles.Keys).IsEquivalentTo([cy.AccountId]);
        await Assert.That(roles[cy.AccountId]).IsEqualTo(HouseholdRole.Owner);
        await Assert.That(await IsBeingDeletedAsync(ben.Caller.HouseholdId)).IsFalse();
    }

    [Test]
    public async Task A_member_joins_with_the_time_of_joining_kept()
    {
        App.Clock.Set(Noon);
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        App.Clock.Set(Noon.AddHours(2));
        await ben.JoinAsync(App, sam);

        await Assert
            .That(await GetJoinedAtAsync(sam.Caller.HouseholdId, sam.AccountId))
            .IsEqualTo(Noon);
        await Assert
            .That(await GetJoinedAtAsync(sam.Caller.HouseholdId, ben.AccountId))
            .IsEqualTo(Noon.AddHours(2));
    }

    [Test]
    public async Task Three_The_only_admin_deleting_their_own_account_is_refused_and_nothing_changes()
    {
        await App.RemoveAllAdminsAsync();
        var ana = await RegisteredAccount.RegisterAsync(App, "Ana");
        await App.MakeAdminAsync(ana.AccountId);

        var result = await Delete(ana.AccountId, ana.AccountId, await GetEmailAsync(ana.AccountId));

        await Assert.That(result.HasError<LastAdmin>()).IsTrue();
        await Assert.That(await CountAsync("Accounts", "Id", ana.AccountId)).IsEqualTo(1);
        await Assert
            .That(await CountAsync("Households", "Id", ana.Caller.HouseholdId))
            .IsEqualTo(1);
        await Assert.That(await IsBeingDeletedAsync(ana.Caller.HouseholdId)).IsFalse();
        await Assert
            .That(await ListAdminActionsAsync(ana.AccountId, AdminActionKind.AccountDeleted))
            .IsEmpty();
    }

    [Test]
    public async Task Three_An_admin_who_is_not_the_last_may_be_deleted_and_the_admin_who_made_them_one_is_kept_without_the_link()
    {
        await App.RemoveAllAdminsAsync();
        var ana = await RegisteredAccount.RegisterAsync(App, "Ana");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        await App.MakeAdminAsync(ana.AccountId);
        App.Clock.Set(Noon);
        await App.Send<Result>(new GrantAdmin(ana.AccountId, ben.AccountId, Noon));

        var result = await Delete(ana.AccountId, ana.AccountId, await GetEmailAsync(ana.AccountId));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert
            .That(await CountAsync("InstanceAdmins", "AccountId", ana.AccountId))
            .IsEqualTo(0);
        await Assert
            .That(await CountAsync("InstanceAdmins", "AccountId", ben.AccountId))
            .IsEqualTo(1);
        await Assert.That(await GetGrantedByAsync(ben.AccountId)).IsNull();
    }

    [Test]
    public async Task Three_A_disabled_account_that_is_the_only_other_admin_does_not_make_the_last_enabled_admin_deletable()
    {
        await App.RemoveAllAdminsAsync();
        var ana = await RegisteredAccount.RegisterAsync(App, "Ana");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        await App.MakeAdminAsync(ana.AccountId);
        await App.MakeAdminAsync(ben.AccountId);
        App.Clock.Set(Noon);
        await App.Send<Result>(new DisableAccount(ana.AccountId, ben.AccountId));

        var refused = await Delete(
            ana.AccountId,
            ana.AccountId,
            await GetEmailAsync(ana.AccountId)
        );
        var disabled = await Delete(
            ana.AccountId,
            ben.AccountId,
            await GetEmailAsync(ben.AccountId)
        );

        await Assert.That(refused.HasError<LastAdmin>()).IsTrue();
        await Assert.That(disabled.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Four_The_deleted_accounts_sessions_tokens_and_connections_stop_and_activity_keeps_the_entry()
    {
        var admin = await App.RegisterAccountAsync(AccountScenes.CreateEmail("ana"), "Ana");
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var bensCaller = await ben.JoinAsync(App, sam);
        var token = (
            await App.Send<Result<IssuedAccessToken>>(new CreateAccessToken(bensCaller, "Laptop"))
        )
            .Value
            .Secret;
        var grant = await InsertOAuthGrantAsync(ben.AccountId, sam.Caller.HouseholdId);
        var authorization = await InsertOAuthTokenAsync(ben.AccountId);
        var kept = await InsertOAuthGrantAsync(sam.AccountId, sam.Caller.HouseholdId);
        var keptToken = await InsertOAuthTokenAsync(sam.AccountId);
        var before = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(token));

        var result = await Delete(admin, ben.AccountId, await GetEmailAsync(ben.AccountId));

        await Assert.That(before.IsSuccess).IsTrue();
        await Assert.That(result.IsSuccess).IsTrue();
        await Assert
            .That(
                (await App.Send<Result>(new CheckSignIn(ben.AccountId))).HasError<NoSuchAccount>()
            )
            .IsTrue();
        await Assert
            .That(
                (await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(token))).IsFailed
            )
            .IsTrue();
        await Assert.That(await GetStatusAsync("OAuthGrants", grant)).IsEqualTo("revoked");
        await Assert.That(await GetStatusAsync("OAuthTokens", authorization)).IsEqualTo("revoked");
        await Assert.That(await GetStatusAsync("OAuthGrants", kept)).IsEqualTo("valid");
        await Assert.That(await GetStatusAsync("OAuthTokens", keptToken)).IsEqualTo("valid");
        await Assert
            .That(await CountAsync("AccessTokens", "AccountId", ben.AccountId))
            .IsEqualTo(0);
        await Assert
            .That(await CountAsync("HouseholdMembers", "AccountId", ben.AccountId))
            .IsEqualTo(0);
        var entries = (
            await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, ben.AccountId, 1))
        )
            .Value
            .Entries;
        await Assert
            .That(entries.Count(e => e.Action == AdminActionKind.AccountDeleted))
            .IsEqualTo(1);
    }

    [Test]
    public async Task Five_What_the_deleted_account_made_stays_and_reads_with_no_name()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var bensCaller = await ben.JoinAsync(App, sam);
        var cookbook = await App.MakeCookbook(sam.Caller, "Weeknights");
        var pie = await App.MakeRecipe(bensCaller, "Pie");
        await App.Add(bensCaller, cookbook, pie);
        await App.Send<Result<RecipeCommentView>>(
            new CommentOnRecipe(bensCaller, cookbook.Id, pie.Id, "Lovely")
        );

        await Delete(ben.AccountId, ben.AccountId, await GetEmailAsync(ben.AccountId));

        var comments = (
            await App.Send<Result<IReadOnlyList<RecipeConversation>>>(
                new ListRecipeComments(sam.Caller, pie.Id)
            )
        )
            .Value.Single()
            .Comments;
        await Assert.That(comments.Single().Comment.Text).IsEqualTo("Lovely");
        await Assert.That(comments.Single().WriterName).IsNull();
        var activity = (
            await App.Send<Result<IReadOnlyList<CookbookActivityEntryView>>>(
                new GetCookbookActivity(sam.Caller, cookbook.Id)
            )
        ).Value;
        await Assert.That(activity).IsNotEmpty();
        await Assert.That(activity.All(e => e.PersonName is null)).IsTrue();
        var versions = (
            await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
                new ListRecipeVersions(sam.Caller, pie.Id)
            )
        ).Value;
        await Assert.That(versions).IsNotEmpty();
        await Assert.That(versions.All(v => v.SavedByName is null)).IsTrue();
        var recipe = await App.Send<Result<Recipe>>(new GetRecipe(sam.Caller, pie.Id));
        await Assert.That(recipe.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Five_An_invitation_the_deleted_account_made_still_works()
    {
        App.Clock.Set(Noon.AddDays(-1));
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var cy = await RegisteredAccount.RegisterAsync(App, "Cy");
        await ben.JoinAsync(App, sam);
        await App.Send<Result<Household>>(new MakeOwner(sam.Caller, ben.AccountId));
        var bensCaller = (
            await App.Send<Result<Caller>>(new ResolveCaller(ben.AccountId, sam.Caller.HouseholdId))
        ).Value;
        var invite = (
            await App.Send<Result<IssuedInvitation>>(new CreateInvitation(bensCaller))
        ).Value;

        await Delete(ben.AccountId, ben.AccountId, await GetEmailAsync(ben.AccountId));
        var joined = await App.Send<Result<Household>>(
            new AcceptInvitation(cy.AccountId, invite.Token)
        );

        await Assert.That(joined.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Six_An_email_that_is_not_the_accounts_is_refused_and_nothing_changes()
    {
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");

        var result = await Delete(ben.AccountId, ben.AccountId, "someone-else@example.com");

        await Assert.That(result.HasError<AccountEmailMismatch>()).IsTrue();
        await Assert.That(await CountAsync("Accounts", "Id", ben.AccountId)).IsEqualTo(1);
        await Assert.That(await IsBeingDeletedAsync(ben.Caller.HouseholdId)).IsFalse();
        await Assert
            .That(await ListAdminActionsAsync(ben.AccountId, AdminActionKind.AccountDeleted))
            .IsEmpty();
    }

    [Test]
    public async Task Six_The_email_is_checked_before_the_last_admin_rule()
    {
        await App.RemoveAllAdminsAsync();
        var ana = await RegisteredAccount.RegisterAsync(App, "Ana");
        await App.MakeAdminAsync(ana.AccountId);

        var result = await Delete(ana.AccountId, ana.AccountId, "wrong@example.com");

        await Assert.That(result.HasError<AccountEmailMismatch>()).IsTrue();
    }

    [Test]
    public async Task Seven_A_sign_in_older_than_five_minutes_or_of_unknown_time_is_refused_before_anything_else()
    {
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var email = await GetEmailAsync(ben.AccountId);
        App.Clock.Set(Noon);

        var old = await App.Send<Result>(
            new DeleteAccount(ben.AccountId, ben.AccountId, email, Noon.AddMinutes(-6))
        );
        var unknown = await App.Send<Result>(
            new DeleteAccount(ben.AccountId, Guid.NewGuid(), "nobody@example.com", null)
        );

        await Assert.That(old.HasError<RecentSignInRequired>()).IsTrue();
        await Assert.That(unknown.HasError<RecentSignInRequired>()).IsTrue();
        await Assert.That(await CountAsync("Accounts", "Id", ben.AccountId)).IsEqualTo(1);
        await Assert.That(await IsBeingDeletedAsync(ben.Caller.HouseholdId)).IsFalse();
    }

    [Test]
    public async Task An_unknown_account_is_refused_as_no_such_account()
    {
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");

        var result = await Delete(ben.AccountId, Guid.NewGuid(), "nobody@example.com");
        var preview = await App.Send<Result<AccountDeletionPreview>>(
            new GetAccountDeletionPreview(Guid.NewGuid())
        );

        await Assert.That(result.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(preview.HasError<NoSuchAccount>()).IsTrue();
    }

    [Test]
    public async Task Eight_The_preview_lists_only_the_households_the_account_is_the_only_member_of()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        await ben.JoinAsync(App, sam);
        var own = await GetHouseholdNameAsync(ben.Caller);

        var preview = await App.Send<Result<AccountDeletionPreview>>(
            new GetAccountDeletionPreview(ben.AccountId)
        );

        await Assert.That(preview.IsSuccess).IsTrue();
        await Assert.That(preview.Value.HouseholdNames).IsEquivalentTo([own]);
        await Assert.That(await CountAsync("Accounts", "Id", ben.AccountId)).IsEqualTo(1);
    }

    [Test]
    public async Task Eight_An_account_with_only_shared_households_previews_none()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        await ben.JoinAsync(App, sam);
        await LeaveOwnHouseholdAsync(ben);

        var preview = await App.Send<Result<AccountDeletionPreview>>(
            new GetAccountDeletionPreview(ben.AccountId)
        );

        await Assert.That(preview.Value.HouseholdNames).IsEmpty();
    }

    private async Task<(
        RegisteredAccount Ben,
        RegisteredAccount Cy,
        RegisteredAccount Dee
    )> RegisterTwoJoinersAsync()
    {
        App.Clock.Set(Noon.AddDays(-10));
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var cy = await RegisteredAccount.RegisterAsync(App, "Cy");
        var dee = await RegisteredAccount.RegisterAsync(App, "Dee");
        App.Clock.Set(Noon.AddDays(-3));
        await dee.JoinAsync(App, ben);
        App.Clock.Set(Noon.AddDays(-2));
        await cy.JoinAsync(App, ben);
        return (ben, cy, dee);
    }

    private static DeleteAccount CreateOwnDeletion(Guid account, string email) =>
        new(account, account, email, Noon.AddMinutes(-1));

    private Task<Result> Delete(Guid actor, Guid account, string email)
    {
        App.Clock.Set(Noon);
        return App.Send<Result>(new DeleteAccount(actor, account, email, Noon.AddMinutes(-1)));
    }

    private async Task<string> GetHouseholdNameAsync(Caller household) =>
        (await App.Send<Result<Household>>(new GetHousehold(household))).Value.Name;

    private async Task<string> GetEmailAsync(Guid accountId) =>
        (await App.Send<Result<Account>>(new GetAccount(accountId))).Value.Email;

    private async Task<IReadOnlyDictionary<Guid, HouseholdRole>> GetMemberRolesAsync(
        RegisteredAccount reader,
        Guid householdId
    )
    {
        var caller = (
            await App.Send<Result<Caller>>(new ResolveCaller(reader.AccountId, householdId))
        ).Value;
        return (
            await App.Send<Result<Household>>(new GetHousehold(caller))
        ).Value.Members.ToDictionary(m => m.AccountId, m => m.Role);
    }

    private async Task<IReadOnlyList<AdminActionEntry>> ListAdminActionsAsync(
        Guid target,
        AdminActionKind kind
    )
    {
        return
        [
            .. (
                await App.Send<Result<AdminActionPage>>(new ListAdminActions(null, target, 1))
            ).Value.Entries.Where(e => e.Action == kind),
        ];
    }

    private async Task LeaveOwnHouseholdAsync(RegisteredAccount who)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            db,
            """DELETE FROM "HouseholdMembers" WHERE "HouseholdId" = @h AND "AccountId" = @a""",
            ("h", who.Caller.HouseholdId),
            ("a", who.AccountId)
        );
    }

    private async Task<Guid> AddOnlyHouseholdAsync(Guid accountId)
    {
        var id = Guid.NewGuid();
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            db,
            """INSERT INTO "Households" ("Id", "Name") VALUES (@h, 'Second')""",
            ("h", id)
        );
        await Databases.Run(
            db,
            """INSERT INTO "HouseholdMembers" ("HouseholdId", "AccountId", "Role") VALUES (@h, @a, 'Owner')""",
            ("h", id),
            ("a", accountId)
        );
        return id;
    }

    private async Task<long> CountAsync(string table, string column, Guid id)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<long>(
            db,
            $"""SELECT count(*) FROM "{table}" WHERE "{column}" = @id""",
            ("id", id)
        );
    }

    private async Task<bool> IsBeingDeletedAsync(Guid householdId)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<bool>(
            db,
            """SELECT "DeletingAt" IS NOT NULL FROM "Households" WHERE "Id" = @id""",
            ("id", householdId)
        );
    }

    private static DateTimeOffset? ToUtc(DateTime? at) =>
        at is { } value ? new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)) : null;

    private async Task<DateTimeOffset?> GetSuspendedAtAsync(Guid householdId)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        return ToUtc(
            await Databases.QueryScalarAsync<DateTime?>(
                db,
                """SELECT "SuspendedAt" FROM "Households" WHERE "Id" = @id""",
                ("id", householdId)
            )
        );
    }

    private async Task<DateTimeOffset?> GetJoinedAtAsync(Guid householdId, Guid accountId)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        return ToUtc(
            await Databases.QueryScalarAsync<DateTime?>(
                db,
                """SELECT "JoinedAt" FROM "HouseholdMembers" WHERE "HouseholdId" = @h AND "AccountId" = @a""",
                ("h", householdId),
                ("a", accountId)
            )
        );
    }

    private async Task<Guid?> GetGrantedByAsync(Guid accountId)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<Guid?>(
            db,
            """SELECT "GrantedBy" FROM "InstanceAdmins" WHERE "AccountId" = @id""",
            ("id", accountId)
        );
    }

    private async Task SetJoinedAtAsync(Guid householdId, Guid accountId, DateTimeOffset? at)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            db,
            """UPDATE "HouseholdMembers" SET "JoinedAt" = @at WHERE "HouseholdId" = @h AND "AccountId" = @a""",
            ("at", (object?)at ?? DBNull.Value),
            ("h", householdId),
            ("a", accountId)
        );
    }

    private async Task SetCreatedAtAsync(Guid accountId, DateTimeOffset? at)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            db,
            """UPDATE "Accounts" SET "CreatedAt" = @at WHERE "Id" = @a""",
            ("at", (object?)at ?? DBNull.Value),
            ("a", accountId)
        );
    }

    private async Task<Guid> InsertOAuthGrantAsync(Guid accountId, Guid householdId)
    {
        var id = Guid.NewGuid();
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            db,
            """
            INSERT INTO "OAuthGrants" ("Id", "ConcurrencyToken", "CreationDate", "Properties", "Status", "Subject", "Type")
            VALUES (@id, 'test', now(), @properties, 'valid', @subject, 'permanent')
            """,
            ("id", id),
            (
                "properties",
                $$"""{"kungfood:household":"{{householdId}}","kungfood:permissions":1}"""
            ),
            ("subject", accountId.ToString())
        );
        return id;
    }

    private async Task<Guid> InsertOAuthTokenAsync(Guid accountId)
    {
        var id = Guid.NewGuid();
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            db,
            """
            INSERT INTO "OAuthTokens" ("Id", "ConcurrencyToken", "CreationDate", "Status", "Subject", "Type")
            VALUES (@id, 'test', now(), 'valid', @subject, 'access_token')
            """,
            ("id", id),
            ("subject", accountId.ToString())
        );
        return id;
    }

    private async Task<string> GetStatusAsync(string table, Guid id)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<string>(
            db,
            $"""SELECT "Status" FROM "{table}" WHERE "Id" = @id""",
            ("id", id)
        );
    }
}
