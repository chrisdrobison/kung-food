namespace KungFood.Architecture.Tests;

public class HandlerRules
{
    private const string SingleHandler =
        "using Wolverine.Attributes;\n\nnamespace Sample;\n\n[WolverineHandler]\npublic static class PinNoteHandler\n{\n    public static void Handle(PinNote command) { }\n}\n";

    [Test]
    public async Task Handlers_are_found_where_they_exist()
    {
        var handlers = HandlerSource.FindHandlerFiles();

        await Assert
            .That(handlers)
            .IsNotEmpty()
            .Because(
                "The scan found no handler anywhere, so the handler rules below would pass on nothing."
            );
        await Assert.That(HandlerSource.IsHandlerFile(SingleHandler)).IsTrue();
        await Assert
            .That(
                HandlerSource.IsHandlerFile(
                    "public static class Names\n{\n    public static string Handle = \"x\";\n}\n"
                )
            )
            .IsFalse();
    }

    [Test]
    public async Task Only_KungFood_Interactors_declares_handlers_in_src()
    {
        var misplaced = HandlerSource
            .FindHandlerFiles()
            .Select(file => file.Path)
            .Where(path => path.StartsWith("src/", StringComparison.Ordinal))
            .Where(path =>
                !path.StartsWith(HandlerSource.InteractorsFolder, StringComparison.Ordinal)
            );

        await Assert
            .That(misplaced)
            .IsEmpty()
            .Because(
                "Handlers live in KungFood.Interactors, in <Slice>/<Slice>Handlers.cs. Transports, Application and data sources only send messages or define them."
            );
    }

    [Test]
    public async Task Every_handler_class_carries_WolverineHandler()
    {
        var unmarked = HandlerSource
            .FindHandlerFiles()
            .Where(file => !HandlerSource.CarriesWolverineHandler(file.Text))
            .Select(file => file.Path);

        await Assert
            .That(unmarked)
            .IsEmpty()
            .Because(
                "Mark each handler class [WolverineHandler] so discovery never depends on a naming convention."
            );
        await Assert.That(HandlerSource.CarriesWolverineHandler(SingleHandler)).IsTrue();
    }

    [Test]
    public async Task A_slice_has_one_handler_class_named_for_the_slice_in_the_plural()
    {
        var misnamed = HandlerSource
            .FindHandlerFiles()
            .SelectMany(file =>
                TypeDeclarations
                    .ReadTopLevelDeclarations(file.Text)
                    .Where(type =>
                        type.Kind == "class"
                        && !type.Name.EndsWith("Handlers", StringComparison.Ordinal)
                    )
                    .Select(type => $"{file.Path}: {type.Name}")
            );

        await Assert
            .That(misnamed)
            .IsEmpty()
            .Because(
                "One class per slice, named <Slice>Handlers, with one Handle overload per message. Do not write a class per message."
            );
        await Assert
            .That(
                TypeDeclarations
                    .ReadTopLevelDeclarations(SingleHandler)
                    .Single()
                    .Name.EndsWith("Handlers", StringComparison.Ordinal)
            )
            .IsFalse();
    }
}
