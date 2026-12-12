using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

public partial class RepositoryRules
{
    private const string FakeSource =
        "public sealed class InMemoryThings(IClock clock)\n    : IThingRepository,\n        IDisposable\n{\n}\n\npublic class Uses\n{\n    private IThingRepository? _things;\n}\n";

    [GeneratedRegex(@"\bclass\s+(?<name>\w+)[^{;]*?:[^{;]*?\bI\w+Repository\b")]
    private static partial Regex RepositoryImplementation();

    [Test]
    public async Task The_scan_finds_a_class_that_implements_a_repository_port_and_not_one_that_uses_it()
    {
        var found = RepositoryImplementation()
            .Matches(FakeSource)
            .Select(match => match.Groups["name"].Value);

        await Assert.That(found).IsEquivalentTo(["InMemoryThings"]);
    }

    [Test]
    public async Task Repository_fakes_live_in_KungFood_Testing()
    {
        var elsewhere = SourceTree
            .CSharpFiles("tests")
            .Where(file =>
                !file.Path.StartsWith("tests/KungFood.Testing/", StringComparison.Ordinal)
                && !file.Path.StartsWith(
                    "tests/KungFood.Architecture.Tests/",
                    StringComparison.Ordinal
                )
            )
            .SelectMany(file =>
                RepositoryImplementation()
                    .Matches(file.Text)
                    .Select(match => $"{file.Path}: {match.Groups["name"].Value}")
            );

        await Assert
            .That(elsewhere)
            .IsEmpty()
            .Because(
                "A repository port has one fake, InMemory<Port> in tests/KungFood.Testing. Extend that one; set up a world with its setup methods."
            );
    }

    private const string MixedSource =
        "public interface IThing\n{\n}\n\npublic sealed class Thing\n{\n}\n";

    [Test]
    public async Task The_type_scan_tells_an_interface_from_a_class()
    {
        var kinds = TypeDeclarations.AllIn(MixedSource).Select(type => type.Kind);

        await Assert.That(kinds).IsEquivalentTo(["interface", "class"]);
    }

    [Test]
    public async Task KungFood_Repositories_declares_only_interfaces()
    {
        var notInterfaces = SourceTree
            .CSharpFiles("src/KungFood.Repositories")
            .SelectMany(file =>
                TypeDeclarations
                    .AllIn(file.Text)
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
            .CSharpFiles("src/KungFood.Application")
            .SelectMany(file =>
                TypeDeclarations
                    .AllIn(file.Text)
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
