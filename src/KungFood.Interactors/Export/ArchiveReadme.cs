using System.Text;

namespace KungFood.Interactors.Export;

internal static class ArchiveReadme
{
    public static byte[] GetBytes() => new UTF8Encoding(false).GetBytes(Text);

    private const string Text = """
        Kung Food export, format version 1
        ===================================

        This is everything your household keeps of its recipes, in files any
        program can open. It was made by code, with no model and no one else's
        data in it.

        What is in it
        -------------
        recipes/<title>-<id>.jsonld
            One file per recipe, a schema.org Recipe in JSON-LD. Other recipe
            apps can read it. Ingredients are written exactly as you wrote them.
            Under the "kungFood" key it also holds what schema.org has no place
            for: ingredient groups with quantities as exact fractions, which words
            of a step link which ingredient, notes, where the recipe came from and,
            for a copy, whose recipe it was.
            "image", when there is one, is the photo's path relative to the file.

        versions/<title>-<id>/<number>.json
            Every saved version of that recipe: its number, when it was saved,
            who saved it, and the whole recipe as it was then.

        cooklog/<title>-<id>.json
            Each time that recipe was cooked, oldest first: the date, the scale as
            an exact fraction, the note and each eater's verdict with the eater's
            name. A recipe never cooked has no file.

        photos/<title>-<id>.<jpg|png|webp|avif|heic>
            The recipe's photo, the original when it is kept and otherwise the
            largest copy, bytes unchanged. A photo still being prepared, or one
            that could not be, is left out and counted in manifest.json.

        cookbooks.json
            Each cookbook's name, colour, description and recipes in the cookbook's
            order, each with the path of its recipe file. The recipe chosen for the
            cover is marked.

        manifest.json
            The format version, when this was made, the household and how many
            recipes, versions, photos, cookbooks and cook log entries are in the archive. It is
            written last, so the counts are of what was written.

        Not included: saved import pages, accounts, sign-in methods and eaters.
        """;
}
