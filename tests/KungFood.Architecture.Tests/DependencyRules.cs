namespace KungFood.Architecture.Tests;

public class DependencyRules
{
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        ["Kitchen"] = [],
        ["Domain"] = ["Kitchen"],
        ["Contracts"] = [],
        ["Application"] = ["Domain", "Kitchen"],
        ["Repositories"] = ["Domain", "Kitchen"],
        ["Interactors"] = ["Application", "Domain", "Kitchen", "Repositories"],
        ["DataSources.Postgres"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.Blobs"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.S3"] = ["DataSources.Blobs", "Domain", "Kitchen", "Repositories"],
        ["DataSources.GoogleCloudStorage"] =
        [
            "DataSources.Blobs",
            "Domain",
            "Kitchen",
            "Repositories",
        ],
        ["DataSources.Documents"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.GoogleDrive"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.Imaging"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.OpenFoodFacts"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.Models"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.Models.Anthropic"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.Models.Bedrock"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.Models.OpenAI"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.PageFetcher"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.RecipePages"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.SignalR"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.Smtp"] = ["Domain", "Kitchen", "Repositories"],
        ["DataSources.YtDlp"] = ["Domain", "Kitchen", "Repositories"],
        ["ServiceDefaults"] = [],
        ["Migrator"] = ["DataSources.Postgres", "ServiceDefaults"],
        ["Web"] =
        [
            "Application",
            "Interactors",
            "Contracts",
            "ServiceDefaults",
            "DataSources.Postgres",
            "DataSources.Blobs",
            "DataSources.S3",
            "DataSources.GoogleCloudStorage",
            "DataSources.Models",
            "DataSources.Models.Anthropic",
            "DataSources.Models.Bedrock",
            "DataSources.Models.OpenAI",
            "DataSources.PageFetcher",
            "DataSources.RecipePages",
            "DataSources.Documents",
            "DataSources.GoogleDrive",
            "DataSources.Imaging",
            "DataSources.OpenFoodFacts",
            "DataSources.SignalR",
            "DataSources.Smtp",
            "DataSources.YtDlp",
        ],
        ["AppHost"] = [],
    };

    private static readonly string[] OutwardPackages =
    [
        "Wolverine",
        "WolverineFx",
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "Microsoft.AspNetCore",
        "Aspire",
    ];

    private static readonly Dictionary<string, string[]> ModelPackages = new()
    {
        ["DataSources.Models"] = [],
        ["DataSources.Models.Anthropic"] = ["Anthropic"],
        ["DataSources.Models.Bedrock"] = ["AWS.Bedrock.MEAI", "AWSSDK.BedrockRuntime"],
        ["DataSources.Models.OpenAI"] = ["OpenAI", "Microsoft.Extensions.AI.OpenAI"],
    };

    private static readonly string[] InteractorForbiddenPackages =
    [
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "Microsoft.AspNetCore",
        "Aspire",
    ];

    private static readonly string[] SpecsForbiddenPackages =
    [
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "Aspire",
    ];

    public static IEnumerable<string> GetProjectNames() => Allowed.Keys;

    public static IEnumerable<string> GetDataSources() => Allowed.Keys.Where(IsDataSource);

    private static bool IsDataSource(string project) =>
        project.StartsWith("DataSources.", StringComparison.Ordinal);

    private static bool Matches(string package, IEnumerable<string> prefixes) =>
        prefixes.Any(f =>
            package == f || package.StartsWith(f + ".", StringComparison.OrdinalIgnoreCase)
        );

    [Test]
    public async Task Every_source_project_has_a_dependency_rule()
    {
        await Assert.That(SourceTree.ListProjects()).IsEquivalentTo(Allowed.Keys.Order());
    }

    [Test]
    [MethodDataSource(nameof(GetProjectNames))]
    public async Task A_project_references_only_the_projects_inside_it(string project)
    {
        var forbidden = SourceTree.ReadProjectReferences(project).Except(Allowed[project]);

        await Assert.That(forbidden).IsEmpty();
    }

    [Test]
    public async Task Data_sources_are_found_under_src_DataSources()
    {
        await Assert.That(GetDataSources()).IsNotEmpty();
        await Assert
            .That(SourceTree.ListProjects().Where(IsDataSource))
            .IsEquivalentTo(GetDataSources().Order());
    }

    [Test]
    [MethodDataSource(nameof(GetDataSources))]
    public async Task A_data_source_cannot_reference_Application(string dataSource)
    {
        var references = SourceTree.ReadProjectReferences(dataSource);

        await Assert
            .That(references)
            .DoesNotContain("Application")
            .Because(
                $"{dataSource} must not reference Application: an adapter that can name a use case is not an adapter. Take what you need from Domain or Repositories."
            );
    }

    [Test]
    public async Task Interactors_cannot_reference_a_data_source()
    {
        var dataSources = SourceTree.ReadProjectReferences("Interactors").Where(IsDataSource);

        await Assert
            .That(dataSources)
            .IsEmpty()
            .Because(
                "Interactors reach a data source only through an interface in Repositories. The host wires the data source in."
            );
    }

    [Test]
    [Arguments("Domain")]
    [Arguments("Kitchen")]
    [Arguments("Application")]
    [Arguments("Repositories")]
    public async Task The_core_resolves_no_messaging_database_or_web_packages(string project)
    {
        var forbidden = SourceTree
            .ReadResolvedPackages(project)
            .Where(p => Matches(p, OutwardPackages));

        await Assert.That(forbidden).IsEmpty();
    }

    [Test]
    [Arguments("Domain")]
    [Arguments("Kitchen")]
    [Arguments("Application")]
    [Arguments("Repositories")]
    [Arguments("Interactors")]
    public async Task The_image_library_is_reached_only_through_the_port(string project)
    {
        var forbidden = SourceTree
            .ReadResolvedPackages(project)
            .Where(p => Matches(p, ["Meziantou.Framework"]));

        await Assert
            .That(forbidden)
            .IsEmpty()
            .Because(
                "Only KungFood.DataSources.Imaging may reference the image library. Everything else uses IImageProcessor."
            );
    }

    [Test]
    [Arguments("Domain")]
    [Arguments("Kitchen")]
    [Arguments("Application")]
    [Arguments("Repositories")]
    [Arguments("Interactors")]
    public async Task The_HTML_parser_is_reached_only_through_the_port(string project)
    {
        var forbidden = SourceTree
            .ReadResolvedPackages(project)
            .Where(p => Matches(p, ["AngleSharp"]));

        await Assert
            .That(forbidden)
            .IsEmpty()
            .Because(
                "Only KungFood.DataSources.RecipePages may reference the HTML parser. Everything else uses IRecipePageReader."
            );
    }

    [Test]
    [Arguments("Domain")]
    [Arguments("Kitchen")]
    [Arguments("Application")]
    [Arguments("Repositories")]
    [Arguments("Interactors")]
    public async Task The_PDF_and_Word_libraries_are_reached_only_through_the_port(string project)
    {
        var forbidden = SourceTree
            .ReadResolvedPackages(project)
            .Where(p => Matches(p, ["PdfPig", "DocumentFormat.OpenXml"]));

        await Assert
            .That(forbidden)
            .IsEmpty()
            .Because(
                "Only KungFood.DataSources.Documents may reference the PDF and Word libraries. Everything else uses IDocumentTextReader and IDocumentPictureReader."
            );
    }

    [Test]
    [Arguments("Domain")]
    [Arguments("Kitchen")]
    [Arguments("Application")]
    [Arguments("Repositories")]
    [Arguments("Interactors")]
    public async Task The_model_SDKs_are_reached_only_through_the_port(string project)
    {
        var forbidden = SourceTree
            .ReadResolvedPackages(project)
            .Where(p => Matches(p, ModelPackages.SelectMany(v => v.Value)));

        await Assert
            .That(forbidden)
            .IsEmpty()
            .Because(
                "Only the KungFood.DataSources.Models libraries may reference a model SDK. Everything else uses IModelGateway."
            );
    }

    [Test]
    [Arguments("DataSources.Models")]
    [Arguments("DataSources.Models.Anthropic")]
    [Arguments("DataSources.Models.Bedrock")]
    [Arguments("DataSources.Models.OpenAI")]
    public async Task A_model_library_carries_only_its_own_vendors_packages(string project)
    {
        var others = ModelPackages
            .Where(v => v.Key != project)
            .SelectMany(v => v.Value)
            .Except(ModelPackages[project]);

        var forbidden = SourceTree.ReadResolvedPackages(project).Where(p => Matches(p, others));

        await Assert
            .That(forbidden)
            .IsEmpty()
            .Because(
                "One library per SDK family: the gateway library holds no vendor SDK, and a provider library holds only its own."
            );
    }

    [Test]
    public async Task Application_resolves_FluentResults_and_no_other_package()
    {
        await Assert
            .That(SourceTree.ReadResolvedPackages("Application"))
            .IsEquivalentTo(["FluentResults"])
            .Because(
                "Application holds messages and refusals, and a refusal is a FluentResults Error. It needs no other package."
            );
    }

    [Test]
    public async Task Repositories_resolves_no_packages_at_all()
    {
        await Assert
            .That(SourceTree.ReadResolvedPackages("Repositories"))
            .IsEmpty()
            .Because("Repositories holds interfaces over Domain types, so it needs no package.");
    }

    [Test]
    public async Task Interactors_hold_Wolverine_and_resolve_no_database_web_or_orchestration_packages()
    {
        var resolved = SourceTree.ReadResolvedPackages("Interactors");

        await Assert.That(resolved).Contains("WolverineFx");
        await Assert
            .That(resolved.Where(p => Matches(p, InteractorForbiddenPackages)))
            .IsEmpty()
            .Because(
                "Interactors may use Wolverine but never EF Core, Npgsql, ASP.NET Core or Aspire. Durability and storage belong to a data source."
            );
    }

    [Test]
    public async Task The_specs_reference_the_core_and_never_a_data_source()
    {
        var references = SourceTree.ReadProjectReferences("Specs", "tests");

        await Assert.That(references).IsNotEmpty();
        await Assert
            .That(
                references.Except([
                    "Application",
                    "Interactors",
                    "Repositories",
                    "Domain",
                    "Kitchen",
                    "Contracts",
                    "Testing",
                ])
            )
            .IsEmpty();
    }

    [Test]
    public async Task The_shared_test_library_references_only_ports_and_the_domain()
    {
        var references = SourceTree.ReadProjectReferences("Testing", "tests");

        await Assert
            .That(references.Except(["Repositories", "Domain", "Kitchen"]))
            .IsEmpty()
            .Because(
                "Fakes and contracts in KungFood.Testing run against any adapter, so they cannot name one or use a use case."
            );
    }

    [Test]
    public async Task The_specs_resolve_no_database_or_orchestration_packages()
    {
        var forbidden = SourceTree
            .ReadResolvedPackages("Specs", "tests")
            .Where(p => Matches(p, SpecsForbiddenPackages));

        await Assert.That(forbidden).IsEmpty();
    }

    [Test]
    public async Task Only_HouseholdFiles_depends_on_the_blob_store_in_Interactors()
    {
        var files = SourceTree.ReadCSharpFiles("src/KungFood.Interactors");
        var users = files
            .Where(file => file.Text.Contains("IBlobStore", StringComparison.Ordinal))
            .Select(file => file.Path);

        await Assert.That(files).IsNotEmpty();
        await Assert
            .That(users)
            .IsEquivalentTo(["src/KungFood.Interactors/Storage/HouseholdFiles.cs"])
            .Because(
                "Every blob a household stores is recorded in its storage ledger. An interactor reaches the blob store through HouseholdFiles, never IBlobStore."
            );
    }
}
