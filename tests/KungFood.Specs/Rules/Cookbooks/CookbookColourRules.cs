using KungFood.Domain.Cookbooks;

namespace KungFood.Specs.Rules.Cookbooks;

public class CookbookColourRules
{
    [Test]
    public async Task A_new_cookbook_gets_the_colour_used_least_the_first_in_order_on_a_tie()
    {
        CookbookColour[] all = Enum.GetValues<CookbookColour>();

        await Assert.That(CookbookColours.PickLeastUsed([])).IsEqualTo(CookbookColour.Green);
        await Assert
            .That(CookbookColours.PickLeastUsed([CookbookColour.Green, CookbookColour.Rust]))
            .IsEqualTo(CookbookColour.Saffron);
        await Assert.That(CookbookColours.PickLeastUsed(all)).IsEqualTo(CookbookColour.Green);
        await Assert
            .That(CookbookColours.PickLeastUsed([.. all, CookbookColour.Green]))
            .IsEqualTo(CookbookColour.Rust);
    }

    [Test]
    public async Task A_colour_is_found_only_by_its_exact_name()
    {
        await Assert.That(CookbookColours.FindByName("Plum")).IsEqualTo(CookbookColour.Plum);
        foreach (var other in new[] { null, "", "plum", "5", "Teal", "Green,Rust", " Plum" })
            await Assert.That(CookbookColours.FindByName(other)).IsNull();
    }
}
