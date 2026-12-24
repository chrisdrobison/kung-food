using KungFood.Domain.Cookbooks;

namespace KungFood.Specs.Rules.Cookbooks;

public class CookbookCoverRules
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();

    private static HashSet<Guid> Photos(params Guid[] ids) => [.. ids];

    [Test]
    public async Task The_chosen_recipe_is_the_cover_only_while_it_is_in_the_cookbook()
    {
        await Assert
            .That(CookbookCovers.PickCover(C, [A, B, C], Photos(B)))
            .IsEqualTo(new CoverPick(C, true));
        await Assert
            .That(CookbookCovers.PickCover(C, [A, B], Photos(B)))
            .IsEqualTo(new CoverPick(B, false));
    }

    [Test]
    public async Task With_none_chosen_the_first_recipe_with_a_ready_photo_is_the_cover_else_the_first_and_an_empty_cookbook_has_none()
    {
        await Assert
            .That(CookbookCovers.PickCover(null, [A, B, C], Photos(C, B)))
            .IsEqualTo(new CoverPick(B, false));
        await Assert
            .That(CookbookCovers.PickCover(null, [A, B], Photos()))
            .IsEqualTo(new CoverPick(A, false));
        await Assert.That(CookbookCovers.PickCover(null, [], Photos(A))).IsNull();
        await Assert.That(CookbookCovers.PickCover(A, [], Photos())).IsNull();
    }
}
