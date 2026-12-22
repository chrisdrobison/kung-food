namespace KungFood.Architecture.Tests;

public class RepositoryRules
{
    private const string MixedSource =
        "public interface IThing\n{\n}\n\npublic sealed class Thing\n{\n}\n";

    [Test]
    public async Task The_type_scan_tells_an_interface_from_a_class()
    {
        var kinds = TypeDeclarations.ReadAllDeclarations(MixedSource).Select(type => type.Kind);

        await Assert.That(kinds).IsEquivalentTo(["interface", "class"]);
    }

    [Test]
    public async Task KungFood_Repositories_declares_only_interfaces()
    {
        var notInterfaces = SourceTree
            .ReadCSharpFiles("src/KungFood.Repositories")
            .SelectMany(file =>
                TypeDeclarations
                    .ReadAllDeclarations(file.Text)
                    .Where(type => type.Kind != "interface")
                    .Select(type => $"{file.Path}: {type.Kind} {type.Name}")
            );

        await Assert
            .That(notInterfaces)
            .IsEmpty()
            .Because(
                "KungFood.Repositories holds ports only, one interface per file. Implementations belong in a data source and types in Domain."
            );
    }

    [Test]
    public async Task KungFood_Application_declares_no_interface()
    {
        var ports = SourceTree
            .ReadCSharpFiles("src/KungFood.Application")
            .SelectMany(file =>
                TypeDeclarations
                    .ReadAllDeclarations(file.Text)
                    .Where(type => type.Kind == "interface")
                    .Select(type => $"{file.Path}: {type.Name}")
            );

        await Assert
            .That(ports)
            .IsEmpty()
            .Because(
                "Application holds messages and refusals. A port is an interface in KungFood.Repositories."
            );
    }
}
