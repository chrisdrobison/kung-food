using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Eaters;
using KungFood.Application.Models;
using KungFood.Application.Recipes;
using KungFood.Domain.Admin;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Recipes;
using KungFood.Domain.Storage;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Models;
using KungFood.Interactors.Storage;
using KungFood.Testing;
using TUnit.Assertions.Enums;
using AddRecipePhoto = KungFood.Application.RecipePhotos.AddRecipePhoto;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Listing and searching households for an admin.</summary>
public class ListingHouseholds
{
    public sealed record Proposal(string Title);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_household_is_listed_with_its_owners_and_what_it_holds_and_never_what_is_in_it()
    {
        var token = CreateSearchMarker();
        var created = new DateTimeOffset(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
        App.Clock.Set(created);
        var ana = await RegisteredAccount.RegisterAsync(App, $"Ana {token}");
        var ben = await RegisteredAccount.RegisterAsync(App, $"Ben {token}");
        var cy = await RegisteredAccount.RegisterAsync(App, $"Cy {token}");
        await cy.JoinAsync(App, ana);
        foreach (var name in new[] { "Robin", "Sky", "Tom" })
            await App.Send<Result<KungFood.Domain.Eaters.Eater>>(
                new AddEater(ana.Caller, name, [])
            );
        foreach (var n in Enumerable.Range(1, 4))
            await AddRecipeAsync(ana.Caller, $"Soup {n}");
        await App.Send<Result<KungFood.Domain.RecipePhotos.RecipePhoto>>(
            new AddRecipePhoto(
                ana.Caller,
                (await ListRecipesAsync(ana.Caller)).First().Id,
                GeneratedPictures.CreatePng(32, 32)
            )
        );

        var listed = (await ListAsync(token)).Households.ToDictionary(h => h.Id);

        var row = listed[ana.Caller.HouseholdId];
        await Assert.That(row.Name).IsEqualTo($"Ana {token}'s household");
        await Assert.That(row.OwnerEmails.Count).IsEqualTo(1);
        await Assert.That(row.MemberCount).IsEqualTo(2);
        await Assert.That(row.EaterCount).IsEqualTo(3);
        await Assert.That(row.RecipeCount).IsEqualTo(4);
        await Assert.That(row.RecipePhotoCount).IsEqualTo(1);
        await Assert.That(row.SpentUsd).IsEqualTo(0m);
        await Assert.That(row.BudgetUsd).IsEqualTo(1m);
        await Assert.That(row.HasOwnBudget).IsFalse();
        await Assert.That(row.CreatedAt).IsEqualTo(created);
        var quiet = listed[ben.Caller.HouseholdId];
        await Assert.That(quiet.MemberCount).IsEqualTo(1);
        await Assert.That(quiet.RecipeCount).IsEqualTo(0);
        await Assert.That(quiet.RecipePhotoCount).IsEqualTo(0);
    }

    [Test]
    public async Task Owners_are_the_emails_of_every_owner_and_a_member_who_is_not_one_is_not_named()
    {
        var token = CreateSearchMarker();
        var ana = await RegisteredAccount.RegisterAsync(App, $"Ana {token}");
        var ben = await RegisteredAccount.RegisterAsync(App, $"Ben {token}");
        var invitation = await ana.InviteAsync(App);
        await App.Send<Result<Household>>(
            new KungFood.Application.Invitations.AcceptInvitation(ben.AccountId, invitation.Token)
        );
        await App.Send<Result>(
            new KungFood.Application.Households.MakeOwner(ana.Caller, ben.AccountId)
        );
        var cy = await RegisteredAccount.RegisterAsync(App, $"Cy {token}");
        await cy.JoinAsync(App, ana);

        var row = (await ListAsync($"Ana {token}")).Households.Single();

        var emailOf = async (Guid id) =>
            (
                await App.Send<Result<KungFood.Domain.Accounts.Account>>(
                    new KungFood.Application.Accounts.GetAccount(id)
                )
            )
                .Value
                .Email;
        await Assert
            .That(row.OwnerEmails)
            .IsEquivalentTo(
                [await emailOf(ana.AccountId), await emailOf(ben.AccountId)],
                CollectionOrdering.Any
            );
        await Assert.That(row.OwnerEmails).DoesNotContain(await emailOf(cy.AccountId));
        await Assert.That(row.MemberCount).IsEqualTo(3);
    }

    [Test]
    public async Task Listing_by_spend_puts_the_household_that_spent_more_first_and_a_search_by_a_members_email_lists_only_theirs()
    {
        var token = CreateSearchMarker();
        var alder = await RegisteredAccount.RegisterAsync(App, $"Alder {token}");
        var birch = await RegisteredAccount.RegisterAsync(App, $"Birch {token}");
        var alderAsk = $"Mix flour {Guid.NewGuid():N}";
        var birchAsk = $"Mix flour {Guid.NewGuid():N}";
        App.Models.Answer(
            ModelAsk.Mentioning(alderAsk),
            new Proposal("A"),
            CreateUsageCosting(0.2m)
        );
        App.Models.Answer(
            ModelAsk.Mentioning(birchAsk),
            new Proposal("B"),
            CreateUsageCosting(0.7m)
        );
        await AskAsync(alder.Caller, alderAsk);
        await AskAsync(birch.Caller, birchAsk);
        var birchEmail = (
            await App.Send<Result<KungFood.Domain.Accounts.Account>>(
                new KungFood.Application.Accounts.GetAccount(birch.AccountId)
            )
        )
            .Value
            .Email;

        var bySpend = await ListAsync(token, AdminHouseholdSort.Spend);
        var byEmail = await ListAsync(birchEmail.ToUpperInvariant());

        await Assert
            .That(bySpend.Households.Select(h => h.Id))
            .IsEquivalentTo(
                [birch.Caller.HouseholdId, alder.Caller.HouseholdId],
                CollectionOrdering.Matching
            );
        await Assert.That(bySpend.Households[0].SpentUsd).IsEqualTo(0.7m);
        await Assert.That(bySpend.Households[1].SpentUsd).IsEqualTo(0.2m);
        await Assert.That(byEmail.Total).IsEqualTo(1);
        await Assert.That(byEmail.Households.Single().Id).IsEqualTo(birch.Caller.HouseholdId);
    }

    [Test]
    public async Task A_household_shows_the_budget_it_has_and_whether_it_is_its_own()
    {
        var token = CreateSearchMarker();
        var ana = await RegisteredAccount.RegisterAsync(App, $"Ana {token}");
        await App.Send<Result>(
            new SetHouseholdModelBudget(Guid.NewGuid(), ana.Caller.HouseholdId, 4m)
        );

        var row = (await ListAsync(token)).Households.Single();

        await Assert.That(row.BudgetUsd).IsEqualTo(4m);
        await Assert.That(row.HasOwnBudget).IsTrue();
    }

    [Test]
    public async Task A_household_shows_what_it_stored_against_the_quota_it_has_and_whether_it_is_its_own()
    {
        var token = CreateSearchMarker();
        var plain = await RegisteredAccount.RegisterAsync(App, $"Plain {token}");
        var own = await RegisteredAccount.RegisterAsync(App, $"Own {token}");
        var free = await RegisteredAccount.RegisterAsync(App, $"Free {token}");
        foreach (var who in new[] { plain, own, free })
            await StoreAsync(who.Caller, 1_000);
        await App.Send<Result>(
            new SetHouseholdStorageQuota(Guid.NewGuid(), own.Caller.HouseholdId, 5)
        );
        await App.Send<Result>(
            new SetHouseholdStorageQuota(Guid.NewGuid(), free.Caller.HouseholdId, null)
        );

        var listed = (await ListAsync(token)).Households.ToDictionary(h => h.Id);

        var row = listed[plain.Caller.HouseholdId];
        await Assert.That(row.StorageUsedBytes).IsEqualTo(1_000);
        await Assert.That(row.StorageQuotaBytes).IsEqualTo(1_073_741_824);
        await Assert.That(row.HasOwnStorageQuota).IsFalse();
        var ownRow = listed[own.Caller.HouseholdId];
        await Assert.That(ownRow.StorageQuotaBytes).IsEqualTo(5 * 1_048_576);
        await Assert.That(ownRow.HasOwnStorageQuota).IsTrue();
        var freeRow = listed[free.Caller.HouseholdId];
        await Assert.That(freeRow.StorageQuotaBytes).IsNull();
        await Assert.That(freeRow.HasOwnStorageQuota).IsTrue();
    }

    [Test]
    public async Task Listing_by_storage_puts_the_household_that_stored_more_first_then_by_name()
    {
        var token = CreateSearchMarker();
        var alder = await RegisteredAccount.RegisterAsync(App, $"Alder {token}");
        var birch = await RegisteredAccount.RegisterAsync(App, $"Birch {token}");
        var cedar = await RegisteredAccount.RegisterAsync(App, $"Cedar {token}");
        await StoreAsync(birch.Caller, 5_000);
        await StoreAsync(alder.Caller, 100);
        await StoreAsync(cedar.Caller, 100);

        var listed = await ListAsync(token, AdminHouseholdSort.Storage);

        await Assert
            .That(listed.Households.Select(h => h.Id))
            .IsEquivalentTo(
                [birch.Caller.HouseholdId, alder.Caller.HouseholdId, cedar.Caller.HouseholdId],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Search_matches_part_of_a_name_ignoring_case_and_reads_percent_literally()
    {
        var token = CreateSearchMarker();
        var wanted = await RegisteredAccount.RegisterAsync(App, $"100% {token}");
        await RegisteredAccount.RegisterAsync(App, $"100x {token}");

        var byName = await ListAsync($"  100% {token.ToUpperInvariant()}  ");

        await Assert
            .That(byName.Households.Select(h => h.Id))
            .IsEquivalentTo([wanted.Caller.HouseholdId]);
    }

    [Test]
    public async Task Households_are_listed_newest_first_then_unknown_creation_times_then_by_name()
    {
        var token = CreateSearchMarker();
        var start = new DateTimeOffset(2026, 11, 1, 8, 0, 0, TimeSpan.Zero);
        App.Clock.Set(start);
        var older = await RegisteredAccount.RegisterAsync(App, $"Older {token}");
        App.Clock.Set(start.AddDays(2));
        var newerB = await RegisteredAccount.RegisterAsync(App, $"B newer {token}");
        var newerA = await RegisteredAccount.RegisterAsync(App, $"A newer {token}");
        var unknown = await RegisteredAccount.RegisterAsync(App, $"Unknown {token}");
        await ForgetCreatedAsync(unknown.Caller.HouseholdId);

        var found = await ListAsync(token);

        await Assert
            .That(found.Households.Select(h => h.Id))
            .IsEquivalentTo(
                [
                    newerA.Caller.HouseholdId,
                    newerB.Caller.HouseholdId,
                    older.Caller.HouseholdId,
                    unknown.Caller.HouseholdId,
                ],
                CollectionOrdering.Matching
            );
        await Assert.That(found.Households[3].CreatedAt).IsNull();
    }

    [Test]
    public async Task Fifty_households_make_a_page_and_the_rest_the_next_one_and_a_page_past_the_end_is_empty()
    {
        var token = CreateSearchMarker();
        foreach (var n in Enumerable.Range(0, 51))
            await RegisteredAccount.RegisterAsync(App, $"Many{n:D2} {token}");

        var first = await ListAsync(token, page: 1);
        var second = await ListAsync(token, page: 2);
        var past = await ListAsync(token, page: 3);

        await Assert.That(first.Households.Count).IsEqualTo(50);
        await Assert.That(first.Total).IsEqualTo(51);
        await Assert.That(second.Households.Count).IsEqualTo(1);
        await Assert.That(past.Households).IsEmpty();
        await Assert.That(past.Total).IsEqualTo(51);
    }

    [Test]
    public async Task A_household_started_by_registering_has_the_time_it_was_made_and_an_older_one_has_none()
    {
        var token = CreateSearchMarker();
        var made = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        App.Clock.Set(made);
        var ana = await RegisteredAccount.RegisterAsync(App, $"Ana {token}");

        var row = (await ListAsync(token)).Households.Single();
        await ForgetCreatedAsync(ana.Caller.HouseholdId);
        var older = (await ListAsync(token)).Households.Single();

        await Assert.That(row.CreatedAt).IsEqualTo(made);
        await Assert.That(older.CreatedAt).IsNull();
    }

    private Task StoreAsync(Caller caller, int bytes) =>
        App.UsePortAsync<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(
                caller.HouseholdId,
                new Blob(new byte[bytes], "application/octet-stream"),
                BlobKind.Photo
            )
        );

    private static string CreateSearchMarker() => Guid.NewGuid().ToString("N");

    private static ModelUsage CreateUsageCosting(decimal usd) =>
        new("a-model", (long)(usd * 1_000_000m), 0, new ModelPrice(1m, 0m));

    private async Task<AdminHouseholdPage> ListAsync(
        string search,
        AdminHouseholdSort sort = AdminHouseholdSort.Newest,
        int page = 1
    ) =>
        (
            await App.Send<Result<AdminHouseholdPage>>(new ListAdminHouseholds(search, sort, page))
        ).Value;

    private Task AddRecipeAsync(Caller caller, string title) =>
        App.Send<Result<KungFood.Domain.Recipes.Recipe>>(
            new CreateRecipe(
                caller,
                title,
                [
                    new IngredientGroupInput(
                        null,
                        [new IngredientLineInput("2 eggs", 2, 1, null, "eggs", null)]
                    ),
                ],
                [new StepGroupInput(null, [new("Whisk.")])]
            )
        );

    private async Task<IReadOnlyList<RecipeListing>> ListRecipesAsync(Caller caller) =>
        (await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(caller))).Value;

    private async Task<Result<ModelAnswer<Proposal>>> AskAsync(Caller caller, string input) =>
        await App.UsePortAsync<ModelCaller, Result<ModelAnswer<Proposal>>>(models =>
            models.AskAsync<Proposal>(
                caller,
                ModelCapability.ExtractRecipe,
                "Read the recipe.",
                input
            )
        );

    private async Task ForgetCreatedAsync(Guid householdId)
    {
        await using var admin = await HouseholdsApart.Databases.Open(
            App.System,
            HouseholdsApart.Databases.AdminResource
        );
        await HouseholdsApart.Databases.Run(
            admin,
            """UPDATE "Households" SET "CreatedAt" = NULL WHERE "Id" = @id""",
            ("id", householdId)
        );
    }
}
