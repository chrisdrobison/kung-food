using KungFood.Domain.CookLog;
using KungFood.Domain.Planning;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Planning;

public class ProposalPicks
{
    private static Guid[] CreateRecipeIds(int count) =>
        [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];

    [Test]
    public async Task No_pick_is_refused_as_empty()
    {
        await Assert.That(WeekProposer.ProblemWithPicks([])).IsEqualTo(ProposalPicksProblem.Empty);
    }

    [Test]
    public async Task A_recipe_named_twice_is_refused_as_repeated()
    {
        var dal = Guid.NewGuid();

        await Assert
            .That(WeekProposer.ProblemWithPicks([dal, Guid.NewGuid(), dal]))
            .IsEqualTo(ProposalPicksProblem.RecipeRepeated);
    }

    [Test]
    public async Task More_picks_than_the_most_are_too_many_and_the_most_can_be_lowered()
    {
        await Assert
            .That(WeekProposer.ProblemWithPicks(CreateRecipeIds(WeekProposer.MaxPicks)))
            .IsNull();
        await Assert
            .That(WeekProposer.ProblemWithPicks(CreateRecipeIds(WeekProposer.MaxPicks + 1)))
            .IsEqualTo(ProposalPicksProblem.TooMany);
        await Assert
            .That(WeekProposer.ProblemWithPicks(CreateRecipeIds(22), 21))
            .IsEqualTo(ProposalPicksProblem.TooMany);
        await Assert.That(WeekProposer.ProblemWithPicks(CreateRecipeIds(21), 21)).IsNull();
    }

    [Test]
    public async Task A_typed_scale_is_the_exact_fraction_and_nothing_typed_is_one()
    {
        await Assert.That(CookLogRules.ParseScale("3/2")).IsEqualTo(new Rational(3, 2));
        await Assert.That(CookLogRules.ParseScale("0.5")).IsEqualTo(new Rational(1, 2));
        await Assert.That(CookLogRules.ParseScale((string?)null)).IsEqualTo(Rational.One);
    }

    [Test]
    [Arguments("lots")]
    [Arguments("0")]
    [Arguments("-1")]
    public async Task A_typed_scale_that_is_not_a_number_above_zero_is_none(string typed)
    {
        await Assert.That(CookLogRules.ParseScale(typed)).IsNull();
    }
}
