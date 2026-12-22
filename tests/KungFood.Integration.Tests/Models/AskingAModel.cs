using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Models;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Models;

/// <summary>Asking the model gateway within a household budget.</summary>
public class AskingAModel
{
    public sealed record Proposal(string Title);

    private static readonly Proposal Pancakes = new("Pancakes");

    private static readonly ModelPrice OneAndFivePerMillion = new(1m, 5m);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static ModelUsage CreateUsage(
        long inputTokens,
        long outputTokens,
        ModelPrice? price = null
    ) => new("a-model", inputTokens, outputTokens, price ?? OneAndFivePerMillion);

    private static string CreateInput() => $"Mix flour {Guid.NewGuid():N}";

    private async Task<Result<ModelAnswer<Proposal>>> AskAsync(Caller caller, string input) =>
        await App.UsePortAsync<ModelCaller, Result<ModelAnswer<Proposal>>>(models =>
            models.AskAsync<Proposal>(
                caller,
                ModelCapability.ExtractRecipe,
                "Read the recipe.",
                input
            )
        );

    private async Task<ModelUsageSummary> GetModelUsageAsync(Caller caller) =>
        await App.Send<ModelUsageSummary>(new GetModelUsage(caller));

    [Test]
    public async Task A_conforming_answer_is_returned_as_a_proposal_with_what_it_used()
    {
        var sam = await App.CreateHouseholdAsync();
        var input = CreateInput();
        var used = CreateUsage(2_000, 500);
        App.Models.Answer(ModelAsk.Mentioning(input), Pancakes, used);

        var asked = await AskAsync(sam, input);

        await Assert.That(asked.IsSuccess).IsTrue();
        await Assert.That(asked.Value.Value).IsEqualTo(Pancakes);
        await Assert.That(asked.Value.Usage).IsEqualTo(used);
        var sent = App.Models.GetAsks(ModelAsk.Mentioning(input)).Single();
        await Assert.That(sent.Capability).IsEqualTo(ModelCapability.ExtractRecipe);
        await Assert.That(sent.Input).IsEqualTo(input);
    }

    [Test]
    public async Task The_usage_says_whether_a_model_is_configured_and_whether_the_budget_is_spent()
    {
        var sam = await App.CreateHouseholdAsync();

        var summary = await GetModelUsageAsync(sam);

        await Assert.That(summary.ModelConfigured).IsTrue();
        await Assert.That(summary.BudgetSpent).IsFalse();
    }

    [Test]
    public async Task With_no_model_available_the_caller_is_told_so_and_nothing_is_recorded()
    {
        var sam = await App.CreateHouseholdAsync();
        var input = CreateInput();
        App.Models.AnswerUnavailable(ModelAsk.Mentioning(input), "no model provider is configured");

        var asked = await AskAsync(sam, input);

        await Assert.That(asked.IsFailed).IsTrue();
        await Assert.That(asked.Errors.Single()).IsTypeOf<ModelUnavailable>();
        await Assert.That(asked.Errors.Single().Message).Contains("no model provider");
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task A_household_at_its_cap_is_refused_with_a_reason_before_anything_is_sent_and_nothing_is_recorded()
    {
        var sam = await App.CreateHouseholdAsync();
        var input = CreateInput();
        App.Models.Answer(ModelAsk.Mentioning(input), Pancakes, CreateUsage(200_000, 160_000));
        await AskAsync(sam, input);
        var sentBefore = App.Models.GetAsks(ModelAsk.Mentioning(input)).Count;
        var callsBefore = (await GetModelUsageAsync(sam)).Calls;

        var refused = await AskAsync(sam, input);

        await Assert.That(refused.IsFailed).IsTrue();
        var error = refused.Errors.Single();
        await Assert.That(error).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(((ModelBudgetSpent)error).SpentUsd).IsEqualTo(1m);
        await Assert.That(((ModelBudgetSpent)error).CapUsd).IsEqualTo(1m);
        await Assert
            .That(App.Models.GetAsks(ModelAsk.Mentioning(input)).Count)
            .IsEqualTo(sentBefore);
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(callsBefore);
        await Assert.That((await GetModelUsageAsync(sam)).BudgetSpent).IsTrue();
    }

    [Test]
    public async Task A_household_just_under_its_cap_is_still_served_and_may_overshoot_with_that_call()
    {
        var sam = await App.CreateHouseholdAsync();
        var input = CreateInput();
        App.Models.Answer(ModelAsk.Mentioning(input), Pancakes, CreateUsage(200_000, 159_999));
        await AskAsync(sam, input);
        App.Models.Answer(ModelAsk.Mentioning(input), Pancakes, CreateUsage(2_000_000, 0));

        var overshoot = await AskAsync(sam, input);
        var next = await AskAsync(sam, input);

        await Assert.That(overshoot.IsSuccess).IsTrue();
        await Assert.That(next.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
    }

    [Test]
    public async Task An_answer_that_does_not_fit_its_schema_is_an_error_not_data_and_its_tokens_are_still_recorded()
    {
        var sam = await App.CreateHouseholdAsync();
        var input = CreateInput();
        App.Models.AnswerNonConforming(
            ModelAsk.Mentioning(input),
            "title is missing",
            CreateUsage(1_000_000, 200_000)
        );

        var asked = await AskAsync(sam, input);

        await Assert.That(asked.IsFailed).IsTrue();
        await Assert.That(asked.Errors.Single()).IsTypeOf<ModelAnswerNotUsable>();
        var summary = await GetModelUsageAsync(sam);
        await Assert.That(summary.SpentUsd).IsEqualTo(2m);
        await Assert.That(summary.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task A_successful_call_records_its_tokens_model_and_exact_cost_against_the_household()
    {
        var sam = await App.CreateHouseholdAsync();
        var input = CreateInput();
        var at = new DateTimeOffset(2026, 12, 15, 10, 30, 0, TimeSpan.Zero);
        App.Clock.Set(at);
        App.Models.Answer(
            ModelAsk.Mentioning(input),
            Pancakes,
            CreateUsage(1_234, 567, new ModelPrice(0.10m, 0.50m))
        );

        await AskAsync(sam, input);

        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await using var command = new Npgsql.NpgsqlCommand(
            """
            SELECT "Model", "Capability", "InputTokens", "OutputTokens", "CostUsd", "At", "CalledBy"
            FROM "ModelCalls" WHERE "HouseholdId" = @household
            """,
            admin
        );
        command.Parameters.AddWithValue("household", sam.HouseholdId);
        await using var reader = await command.ExecuteReaderAsync();
        await Assert.That(await reader.ReadAsync()).IsTrue();
        await Assert.That(reader.GetString(0)).IsEqualTo("a-model");
        await Assert.That(reader.GetString(1)).IsEqualTo(nameof(ModelCapability.ExtractRecipe));
        await Assert.That(reader.GetInt64(2)).IsEqualTo(1_234);
        await Assert.That(reader.GetInt64(3)).IsEqualTo(567);
        await Assert.That(reader.GetDecimal(4)).IsEqualTo(0.0004069m);
        await Assert.That(reader.GetFieldValue<DateTimeOffset>(5)).IsEqualTo(at);
        await Assert.That(reader.GetGuid(6)).IsEqualTo(sam.AccountId);
        await Assert.That(await reader.ReadAsync()).IsFalse();
    }

    [Test]
    public async Task The_budget_is_counted_per_calendar_month_in_utc_and_starts_again_with_the_next()
    {
        var sam = await App.CreateHouseholdAsync();
        var input = CreateInput();
        App.Clock.Set(new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero));
        App.Models.Answer(ModelAsk.Mentioning(input), Pancakes, CreateUsage(1_000_000, 0));
        await AskAsync(sam, input);

        var lastSecond = await AskAsync(sam, input);
        App.Clock.Advance(TimeSpan.FromSeconds(1));
        var firstSecond = await AskAsync(sam, input);
        var january = await GetModelUsageAsync(sam);

        await Assert.That(lastSecond.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(firstSecond.IsSuccess).IsTrue();
        await Assert.That(january.SpentUsd).IsEqualTo(1m);
        await Assert.That(january.Calls).IsEqualTo(1);
        await Assert
            .That(january.MonthStart)
            .IsEqualTo(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
        await Assert
            .That(january.MonthEnd)
            .IsEqualTo(new DateTimeOffset(2027, 2, 1, 0, 0, 0, TimeSpan.Zero));
    }

    [Test]
    public async Task One_households_spending_never_counts_against_another()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var input = CreateInput();
        App.Models.Answer(ModelAsk.Mentioning(input), Pancakes, CreateUsage(1_000_000, 0));
        await AskAsync(sam, input);

        var samAgain = await AskAsync(sam, input);
        var alexFirst = await AskAsync(alex, input);

        await Assert.That(samAgain.IsFailed).IsTrue();
        await Assert.That(alexFirst.IsSuccess).IsTrue();
        await Assert.That((await GetModelUsageAsync(alex)).SpentUsd).IsEqualTo(1m);
    }

    [Test]
    public async Task The_default_cap_is_one_dollar()
    {
        var sam = await App.CreateHouseholdAsync();

        var summary = await GetModelUsageAsync(sam);

        await Assert.That(summary.CapUsd).IsEqualTo(1.00m);
        await Assert.That(summary.SpentUsd).IsEqualTo(0m);
    }

    [Test]
    public async Task A_cap_of_zero_refuses_every_call_and_nothing_is_sent()
    {
        var sam = await App.CreateHouseholdAsync();
        var input = CreateInput();
        App.Models.Answer(ModelAsk.Mentioning(input), Pancakes, CreateUsage(1, 1));

        await App.Send<Result>(new SetHouseholdModelBudget(Guid.NewGuid(), sam.HouseholdId, 0m));

        var refused = await App.UsePortAsync<ModelCaller, Result<ModelAnswer<Proposal>>>(caller =>
            caller.AskAsync<Proposal>(sam, ModelCapability.ExtractRecipe, "Read the recipe.", input)
        );

        await Assert.That(refused.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(input))).IsEmpty();
    }
}
