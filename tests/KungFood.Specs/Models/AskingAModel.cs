using FluentResults;
using KungFood.Application.Models;
using KungFood.Domain.Models;
using KungFood.Interactors.Models;
using KungFood.Specs.Eaters;
using KungFood.Testing;

namespace KungFood.Specs.Models;

public class AskingAModel
{
    private static readonly ModelsSystem.Proposal Pancakes = new("Pancakes");

    [Test]
    public async Task A_conforming_answer_is_returned_as_a_proposal_with_what_it_used()
    {
        await using var system = await ModelsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var used = ModelsSystem.Used(2_000, 500);
        system.Fake<FakeModelGateway>().Answers(Pancakes, used);

        var asked = await system
            .Fake<ModelCaller>()
            .AskAsync<ModelsSystem.Proposal>(
                sam.Caller,
                ModelCapability.ExtractRecipe,
                "Read the recipe.",
                "Mix flour."
            );

        await Assert.That(asked.IsSuccess).IsTrue();
        await Assert.That(asked.Value.Value).IsEqualTo(Pancakes);
        await Assert.That(asked.Value.Usage).IsEqualTo(used);
        var sent = system.Fake<FakeModelGateway>().Asked.Single();
        await Assert.That(sent.Capability).IsEqualTo(ModelCapability.ExtractRecipe);
        await Assert.That(sent.Input).IsEqualTo("Mix flour.");
    }

    [Test]
    public async Task With_no_model_available_the_caller_is_told_so_and_nothing_is_recorded()
    {
        await using var system = await ModelsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        system.Fake<FakeModelGateway>().IsUnavailable("no model provider is configured");

        var asked = await ModelsSystem.Ask(system, sam.Caller);

        await Assert.That(asked.IsFailed).IsTrue();
        await Assert.That(asked.Errors.Single()).IsTypeOf<ModelUnavailable>();
        await Assert.That(asked.Errors.Single().Message).Contains("no model provider");
        await Assert.That(system.Fake<InMemoryModelUsageRepository>().Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_household_at_its_cap_is_refused_with_a_reason_before_anything_is_sent_and_nothing_is_recorded()
    {
        await using var system = await ModelsSystem.StartAsync(monthlyCapUsd: 0.50m);
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        system.Fake<FakeModelGateway>().Answers(Pancakes, ModelsSystem.Used(100_000, 80_000));
        await ModelsSystem.Ask(system, sam.Caller);
        var gateway = system.Fake<FakeModelGateway>();
        var callsBefore = system.Fake<InMemoryModelUsageRepository>().Count;
        var sentBefore = gateway.Asked.Count;

        var refused = await ModelsSystem.Ask(system, sam.Caller);

        await Assert.That(refused.IsFailed).IsTrue();
        var error = refused.Errors.Single();
        await Assert.That(error).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(((ModelBudgetSpent)error).SpentUsd).IsEqualTo(0.5m);
        await Assert.That(((ModelBudgetSpent)error).CapUsd).IsEqualTo(0.5m);
        await Assert.That(gateway.Asked.Count).IsEqualTo(sentBefore);
        await Assert.That(system.Fake<InMemoryModelUsageRepository>().Count).IsEqualTo(callsBefore);
    }

    [Test]
    public async Task A_household_just_under_its_cap_is_still_served_and_may_overshoot_with_that_call()
    {
        await using var system = await ModelsSystem.StartAsync(monthlyCapUsd: 0.50m);
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        system.Fake<FakeModelGateway>().Answers(Pancakes, ModelsSystem.Used(100_000, 79_999));
        await ModelsSystem.Ask(system, sam.Caller);
        system.Fake<FakeModelGateway>().Answers(Pancakes, ModelsSystem.Used(2_000_000, 0));

        var overshoot = await ModelsSystem.Ask(system, sam.Caller);
        var next = await ModelsSystem.Ask(system, sam.Caller);

        await Assert.That(overshoot.IsSuccess).IsTrue();
        await Assert.That(next.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
    }

    [Test]
    public async Task An_answer_that_does_not_fit_its_schema_is_an_error_not_data_and_its_tokens_are_still_recorded()
    {
        await using var system = await ModelsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        system
            .Fake<FakeModelGateway>()
            .AnswersOutOfSchema("title is missing", ModelsSystem.Used(1_000_000, 200_000));

        var asked = await ModelsSystem.Ask(system, sam.Caller);

        await Assert.That(asked.IsFailed).IsTrue();
        await Assert.That(asked.Errors.Single()).IsTypeOf<ModelAnswerNotUsable>();
        var summary = await ModelsSystem.UsageOf(system, sam.Caller);
        await Assert.That(summary.SpentUsd).IsEqualTo(2m);
        await Assert.That(summary.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task A_successful_call_records_its_tokens_model_and_exact_cost_against_the_household()
    {
        await using var system = await ModelsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var price = new ModelPrice(0.10m, 0.50m);
        system.Fake<FakeModelGateway>().Answers(Pancakes, ModelsSystem.Used(1_234, 567, price));

        await ModelsSystem.Ask(system, sam.Caller);

        var recorded = system.Fake<InMemoryModelUsageRepository>().Calls(sam.Caller.HouseholdId);
        var call = recorded.Single();
        await Assert.That(call.Model).IsEqualTo("a-model");
        await Assert.That(call.Capability).IsEqualTo(ModelCapability.ExtractRecipe);
        await Assert.That(call.InputTokens).IsEqualTo(1_234);
        await Assert.That(call.OutputTokens).IsEqualTo(567);
        await Assert.That(call.CostUsd).IsEqualTo(0.0004069m);
        await Assert.That(call.CalledBy).IsEqualTo(sam.AccountId);
        await Assert.That(call.At).IsEqualTo(system.Fake<FakeClock>().GetUtcNow());
    }

    [Test]
    public async Task Cost_is_computed_exactly_with_decimals_from_the_configured_prices()
    {
        var price = new ModelPrice(0.1m, 0.2m);

        await Assert.That(price.CostOf(1, 0)).IsEqualTo(0.0000001m);
        await Assert.That(price.CostOf(3_000_000, 0)).IsEqualTo(0.3m);
        await Assert.That(price.CostOf(1_000_000, 1_000_000)).IsEqualTo(0.3m);
        await Assert.That(price.CostOf(0, 0)).IsEqualTo(0m);
        await Assert.That(new ModelPrice(0m, 0m).CostOf(9_000_000, 9_000_000)).IsEqualTo(0m);
    }

    [Test]
    public async Task The_budget_is_counted_per_calendar_month_in_utc_and_starts_again_with_the_next()
    {
        await using var system = await ModelsSystem.StartAsync(monthlyCapUsd: 1m);
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var clock = system.Fake<FakeClock>();
        clock.Advance(
            new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero) - clock.GetUtcNow()
        );
        system.Fake<FakeModelGateway>().Answers(Pancakes, ModelsSystem.Used(1_000_000, 0));
        await ModelsSystem.Ask(system, sam.Caller);

        var lastSecond = await ModelsSystem.Ask(system, sam.Caller);
        clock.Advance(TimeSpan.FromSeconds(1));
        var firstSecond = await ModelsSystem.Ask(system, sam.Caller);
        var january = await ModelsSystem.UsageOf(system, sam.Caller);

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
        await using var system = await ModelsSystem.StartAsync(monthlyCapUsd: 1m);
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        system.Fake<FakeModelGateway>().Answers(Pancakes, ModelsSystem.Used(1_000_000, 0));
        await ModelsSystem.Ask(system, sam.Caller);

        var samAgain = await ModelsSystem.Ask(system, sam.Caller);
        var alexFirst = await ModelsSystem.Ask(system, alex.Caller);

        await Assert.That(samAgain.IsFailed).IsTrue();
        await Assert.That(alexFirst.IsSuccess).IsTrue();
        await Assert.That((await ModelsSystem.UsageOf(system, alex.Caller)).SpentUsd).IsEqualTo(1m);
    }

    [Test]
    public async Task The_default_cap_is_one_dollar_and_a_cap_of_zero_refuses_every_call()
    {
        await using var defaulted = await ModelsSystem.StartAsync();
        await using var zero = await ModelsSystem.StartAsync(monthlyCapUsd: 0m);
        var sam = await SignedUpAccount.RegisterAsync(defaulted, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(zero, "alex@example.com", "Alex");
        zero.Fake<FakeModelGateway>().Answers(Pancakes, ModelsSystem.Used(1, 1));

        var summary = await ModelsSystem.UsageOf(defaulted, sam.Caller);
        var refused = await ModelsSystem.Ask(zero, alex.Caller);

        await Assert.That(summary.CapUsd).IsEqualTo(1.00m);
        await Assert.That(summary.SpentUsd).IsEqualTo(0m);
        await Assert.That(refused.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(zero.Fake<FakeModelGateway>().Asked).IsEmpty();
    }
}
