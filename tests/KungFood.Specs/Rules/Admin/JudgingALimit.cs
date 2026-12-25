using KungFood.Domain.Admin;

namespace KungFood.Specs.Rules.Admin;

public class JudgingALimit
{
    [Test]
    [Arguments("0", "5", LimitUse.Fine)]
    [Arguments("4.49", "5", LimitUse.Fine)]
    [Arguments("4.50", "5", LimitUse.Close)]
    [Arguments("4.99", "5", LimitUse.Close)]
    [Arguments("5", "5", LimitUse.Reached)]
    [Arguments("5.01", "5", LimitUse.Reached)]
    [Arguments("9663676415", "10737418240", LimitUse.Fine)]
    [Arguments("9663676416", "10737418240", LimitUse.Close)]
    public async Task A_use_is_close_from_nine_tenths_of_its_limit_and_reached_at_it(
        string used,
        string limit,
        LimitUse expected
    )
    {
        var judged = LimitUseRules.JudgeUse(Parse(used), Parse(limit));

        await Assert.That(judged).IsEqualTo(expected);
    }

    [Test]
    public async Task No_limit_and_a_limit_of_0_are_fine_whatever_is_used()
    {
        await Assert.That(LimitUseRules.JudgeUse(1_000m, null)).IsEqualTo(LimitUse.Fine);
        await Assert.That(LimitUseRules.JudgeUse(1_000m, 0m)).IsEqualTo(LimitUse.Fine);
    }

    private static decimal Parse(string amount) =>
        decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);
}
