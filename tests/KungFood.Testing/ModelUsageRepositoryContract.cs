using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>What every <see cref="IModelUsageRepository"/> does. The Postgres adapter inherits it.</summary>
public abstract class ModelUsageRepositoryContract
{
    private static readonly DateTimeOffset December = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    protected abstract Task<IModelUsageRepository> CreateRepositoryAsync();

    /// <summary>A household the repository can keep calls for.</summary>
    protected abstract Task<Guid> NewHouseholdAsync();

    [Test]
    public async Task A_household_with_no_calls_has_spent_nothing()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();

        var spend = await repository.GetSpendAsync(household, new UsageMonth(December));

        await Assert.That(spend).IsEqualTo(ModelSpend.None);
    }

    [Test]
    public async Task Costs_add_up_exactly_with_no_floating_point_drift()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        await repository.AddAsync(household, Call(0.1m, December));
        await repository.AddAsync(household, Call(0.2m, December.AddDays(1)));
        await repository.AddAsync(household, Call(0.0000001m, December.AddDays(2)));

        var spend = await repository.GetSpendAsync(household, new UsageMonth(December));

        await Assert.That(spend.CostUsd).IsEqualTo(0.3000001m);
        await Assert.That(spend.Calls).IsEqualTo(3);
    }

    [Test]
    public async Task A_call_is_counted_in_the_month_it_was_made_and_the_month_is_half_open_in_utc()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var december = new UsageMonth(December);
        await repository.AddAsync(household, Call(1m, december.Start));
        await repository.AddAsync(household, Call(2m, december.End.AddMicroseconds(-1)));
        await repository.AddAsync(household, Call(4m, december.End));
        await repository.AddAsync(household, Call(8m, december.Start.AddMicroseconds(-1)));

        var inDecember = await repository.GetSpendAsync(household, december);
        var inJanuary = await repository.GetSpendAsync(household, new UsageMonth(december.End));

        await Assert.That(inDecember.CostUsd).IsEqualTo(3m);
        await Assert.That(inDecember.Calls).IsEqualTo(2);
        await Assert.That(inJanuary.CostUsd).IsEqualTo(4m);
    }

    [Test]
    public async Task A_call_at_an_offset_is_counted_by_its_utc_instant()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var lateDecember = new DateTimeOffset(2026, 12, 31, 20, 0, 0, TimeSpan.FromHours(-5));
        await repository.AddAsync(household, Call(5m, lateDecember));

        var december = await repository.GetSpendAsync(household, new UsageMonth(December));
        var january = await repository.GetSpendAsync(
            household,
            new UsageMonth(new DateTimeOffset(2027, 1, 15, 0, 0, 0, TimeSpan.Zero))
        );

        await Assert.That(december.CostUsd).IsEqualTo(0m);
        await Assert.That(january.CostUsd).IsEqualTo(5m);
    }

    [Test]
    public async Task One_household_never_sees_another_households_calls()
    {
        var repository = await CreateRepositoryAsync();
        var first = await NewHouseholdAsync();
        var second = await NewHouseholdAsync();
        await repository.AddAsync(first, Call(7m, December));

        var spendOfSecond = await repository.GetSpendAsync(second, new UsageMonth(December));
        var spendOfFirst = await repository.GetSpendAsync(first, new UsageMonth(December));

        await Assert.That(spendOfSecond).IsEqualTo(ModelSpend.None);
        await Assert.That(spendOfFirst.CostUsd).IsEqualTo(7m);
    }

    private static ModelCall Call(decimal costUsd, DateTimeOffset at) =>
        new(
            Guid.NewGuid(),
            ModelCapability.ExtractRecipe,
            "a-model",
            1_000,
            200,
            costUsd,
            at,
            Guid.NewGuid()
        );
}
