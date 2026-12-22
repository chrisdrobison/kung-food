using KungFood.Domain.CookLog;

namespace KungFood.Specs.Rules.CookLog;

public class CookLogDates
{
    private static readonly DateOnly Today = new(2026, 12, 7);

    [Test]
    public async Task Today_and_a_day_ahead_are_allowed_for_a_member_east_of_the_server()
    {
        await Assert.That(CookLogRules.FindDateProblem(Today, Today)).IsNull();
        await Assert.That(CookLogRules.FindDateProblem(Today.AddDays(1), Today)).IsNull();
    }

    [Test]
    public async Task A_date_more_than_a_day_ahead_is_in_the_future()
    {
        await Assert
            .That(CookLogRules.FindDateProblem(Today.AddDays(2), Today))
            .IsEqualTo(CookLogDateProblem.Future);
    }

    [Test]
    public async Task A_date_before_1900_is_too_old_and_the_first_of_january_1900_is_not()
    {
        await Assert
            .That(CookLogRules.FindDateProblem(new DateOnly(1899, 12, 31), Today))
            .IsEqualTo(CookLogDateProblem.TooOld);
        await Assert.That(CookLogRules.FindDateProblem(new DateOnly(1900, 1, 1), Today)).IsNull();
    }

    [Test]
    public async Task No_date_is_missing()
    {
        await Assert
            .That(CookLogRules.FindDateProblem(null, Today))
            .IsEqualTo(CookLogDateProblem.Missing);
    }
}
