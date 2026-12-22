using KungFood.Domain.CookbookActivity;

namespace KungFood.Specs.Rules.CookbookActivity;

public class WhatIsNewInCookbookActivity
{
    private static readonly Guid Mine = Guid.NewGuid();
    private static readonly Guid Theirs = Guid.NewGuid();

    private static DateTimeOffset GetTimeAtMinute(int minute) =>
        new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero).AddMinutes(minute);

    private static CookbookHappening CreateHappeningBy(Guid household, int minute) =>
        new(
            CookbookActivityKind.Added,
            Guid.NewGuid(),
            "Leek pie",
            Guid.NewGuid(),
            household,
            GetTimeAtMinute(minute),
            null
        );

    [Test]
    public async Task With_no_mark_and_no_acceptance_what_another_household_did_is_new()
    {
        await Assert
            .That(CookbookActivityRules.IsNew(CreateHappeningBy(Theirs, 1), Mine, null, null))
            .IsTrue();
    }

    [Test]
    public async Task What_the_readers_own_household_did_is_never_new()
    {
        await Assert
            .That(CookbookActivityRules.IsNew(CreateHappeningBy(Mine, 1), Mine, null, null))
            .IsFalse();
    }

    [Test]
    public async Task What_happened_at_or_before_the_mark_is_not_new_and_later_is()
    {
        await Assert
            .That(
                CookbookActivityRules.IsNew(
                    CreateHappeningBy(Theirs, 5),
                    Mine,
                    GetTimeAtMinute(5),
                    null
                )
            )
            .IsFalse();
        await Assert
            .That(
                CookbookActivityRules.IsNew(
                    CreateHappeningBy(Theirs, 4),
                    Mine,
                    GetTimeAtMinute(5),
                    null
                )
            )
            .IsFalse();
        await Assert
            .That(
                CookbookActivityRules.IsNew(
                    CreateHappeningBy(Theirs, 6),
                    Mine,
                    GetTimeAtMinute(5),
                    null
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task What_happened_before_the_acceptance_is_not_new_and_at_it_or_after_is()
    {
        await Assert
            .That(
                CookbookActivityRules.IsNew(
                    CreateHappeningBy(Theirs, 4),
                    Mine,
                    null,
                    GetTimeAtMinute(5)
                )
            )
            .IsFalse();
        await Assert
            .That(
                CookbookActivityRules.IsNew(
                    CreateHappeningBy(Theirs, 5),
                    Mine,
                    null,
                    GetTimeAtMinute(5)
                )
            )
            .IsTrue();
        await Assert
            .That(
                CookbookActivityRules.IsNew(
                    CreateHappeningBy(Theirs, 6),
                    Mine,
                    null,
                    GetTimeAtMinute(5)
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task Both_limits_apply_together()
    {
        await Assert
            .That(
                CookbookActivityRules.IsNew(
                    CreateHappeningBy(Theirs, 7),
                    Mine,
                    GetTimeAtMinute(8),
                    GetTimeAtMinute(5)
                )
            )
            .IsFalse();
        await Assert
            .That(
                CookbookActivityRules.IsNew(
                    CreateHappeningBy(Theirs, 9),
                    Mine,
                    GetTimeAtMinute(8),
                    GetTimeAtMinute(5)
                )
            )
            .IsTrue();
    }
}
