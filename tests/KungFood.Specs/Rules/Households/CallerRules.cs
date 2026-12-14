using KungFood.Domain.Households;

namespace KungFood.Specs.Rules.Households;

public class CallerRules
{
    [Test]
    public async Task A_caller_cannot_be_made_without_an_account_or_a_household()
    {
        await Assert
            .That(() => new Caller(Guid.Empty, Guid.NewGuid()))
            .Throws<ArgumentOutOfRangeException>();
        await Assert
            .That(() => new Caller(Guid.NewGuid(), Guid.Empty))
            .Throws<ArgumentOutOfRangeException>();
    }
}
