namespace KungFood.Architecture.Tests;

public class OneTypePerFile
{
    [Test]
    public async Task The_type_scan_counts_each_top_level_type()
    {
        var two = "public record A;\n\npublic enum B\n{\n    X,\n}\n";
        var nested = "public sealed class A\n{\n    private sealed class B;\n}\n";

        await Assert
            .That(TypeDeclarations.ReadTopLevelDeclarations(two).Select(t => t.Name))
            .IsEquivalentTo(["A", "B"]);
        await Assert
            .That(TypeDeclarations.ReadTopLevelDeclarations(nested).Select(t => t.Name))
            .IsEquivalentTo(["A"]);
    }

    [Test]
    public async Task Every_C_sharp_file_in_src_and_tests_declares_at_most_one_top_level_type()
    {
        var files = SourceTree.ReadCSharpFiles("src", "tests");

        var crowded = files
            .Select(file =>
                (file.Path, Types: TypeDeclarations.ReadTopLevelDeclarations(file.Text))
            )
            .Where(file => file.Types.Count > 1)
            .Select(file => $"{file.Path}: {string.Join(", ", file.Types.Select(t => t.Name))}");

        await Assert
            .That(
                files.Count(file => TypeDeclarations.ReadTopLevelDeclarations(file.Text).Count == 1)
            )
            .IsGreaterThan(20)
            .Because("The scan found almost no types, so the rule would pass on nothing.");
        await Assert
            .That(crowded)
            .IsEmpty()
            .Because("One type per file, named after the type. Move each type to its own file.");
    }

    [Test]
    public async Task Files_use_file_scoped_namespaces()
    {
        var blocks = SourceTree
            .ReadCSharpFiles("src", "tests")
            .Where(file => TypeDeclarations.UsesBlockScopedNamespace(file.Text))
            .Select(file => file.Path);

        await Assert
            .That(blocks)
            .IsEmpty()
            .Because(
                "Use `namespace X;`. The one-type-per-file scan reads types declared in column 0."
            );
    }
}
