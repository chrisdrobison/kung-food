using KungFood.Domain.AccessTokens;

namespace KungFood.Specs.Rules.AccessTokens;

public class AccessTokenNames
{
    [Test]
    public async Task A_name_of_one_to_sixty_characters_is_kept_without_the_space_around_it()
    {
        await Assert
            .That(AccessTokenRules.CleanName("  Claude Code on my laptop "))
            .IsEqualTo("Claude Code on my laptop");
        await Assert.That(AccessTokenRules.CleanName("x")).IsEqualTo("x");
        await Assert
            .That(AccessTokenRules.CleanName(new string('n', 60)))
            .IsEqualTo(new string('n', 60));
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments(
        "a name that is far too long for anyone to want it in a list, over sixty characters"
    )]
    [Arguments("two\nlines")]
    public async Task A_name_that_is_missing_blank_too_long_or_has_a_control_character_will_not_do(
        string? name
    )
    {
        await Assert.That(AccessTokenRules.CleanName(name)).IsNull();
    }
}
