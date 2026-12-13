using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class ImportingSeveralRecipes
{
    [Test]
    public async Task A_chosen_recipe_is_named_by_its_title_before_its_draft_exists_and_pasted_text_has_a_default_name()
    {
        var chosen = new Import(
            Guid.NewGuid(),
            null,
            ImportStatus.Fetched,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            null,
            null,
            Kind: ImportSourceKind.File,
            FileName: "cookbook.pdf",
            PartTitle: "Pear Tart"
        );
        var pasted = chosen with
        {
            Kind = ImportSourceKind.Text,
            FileName = null,
            PartTitle = null,
        };
        var address = pasted with { SourceUrl = new Uri("https://recipes.example/pancakes") };

        await Assert.That(chosen.DisplayName).IsEqualTo("Pear Tart");
        await Assert.That((chosen with { PartTitle = null }).DisplayName).IsEqualTo("cookbook.pdf");
        await Assert.That(pasted.DisplayName).IsEqualTo("Pasted text");
        await Assert.That(address.DisplayName).IsEqualTo("https://recipes.example/pancakes");
    }
}
