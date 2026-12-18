#:sdk Cake.Sdk@7.0.0

using System.Diagnostics;

var target = Argument("target", "Default");
var configuration = Argument("configuration", "Debug");

var root = Context.Environment.WorkingDirectory;
while (!FileExists(root.CombineWithFilePath("KungFood.slnx")))
{
    var parent = root.GetParent();
    if (parent is null || parent.FullPath == root.FullPath)
        throw new CakeException("Run the build from inside the repository.");
    root = parent;
}
Context.Environment.WorkingDirectory = root;

var solution = "KungFood.slnx";
var web = root.Combine("src/web");
var site = root.Combine("doc/site");
var api = "src/KungFood.Web";

// name of the target, test project, results folder
(string Target, string Project, string Results)[] plainTiers =
[
    ("Test-Architecture", "KungFood.Architecture.Tests", "architecture"),
    ("Test-Kitchen", "KungFood.Kitchen.Tests", "kitchen"),
    ("Test-FoodWeights", "KungFood.FoodWeights.Tests", "food-weights"),
    ("Test-Specs", "KungFood.Specs", "specs"),
    ("Test-Imaging", "KungFood.Imaging.Tests", "imaging"),
    ("Test-PageFetcher", "KungFood.PageFetcher.Tests", "page-fetcher"),
    ("Test-RecipePages", "KungFood.RecipePages.Tests", "recipe-pages"),
    ("Test-Documents", "KungFood.Documents.Tests", "documents"),
];

string[] webChecks =
[
    "lint",
    "lint:rule-check",
    "typecheck",
    "build",
    "check:tokens",
    "check:contrast",
    "check:icons",
    "check:pwa",
    "check:api",
    "test",
];

void Run(
    string tool,
    string arguments,
    DirectoryPath? directory = null,
    IDictionary<string, string?>? environment = null
)
{
    var settings = new ProcessSettings
    {
        Arguments = arguments,
        WorkingDirectory = directory ?? root,
        EnvironmentVariables = environment,
    };
    var code = StartProcess(tool, settings);
    if (code != 0)
        throw new CakeException($"{tool} {arguments} ended with exit code {code}.");
}

void Test(
    string project,
    string results,
    IDictionary<string, string?>? environment = null,
    string extraArguments = ""
) =>
    Run(
        "dotnet",
        $"test --project tests/{project} --configuration {configuration} --report-trx --results-directory TestResults/{results} {extraArguments}".TrimEnd(),
        environment: environment
    );

void Npm(string arguments, DirectoryPath? directory = null) =>
    Run(IsRunningOnWindows() ? "npm.cmd" : "npm", arguments, directory ?? web);

// The Integration and Acceptance tiers start the system themselves and fail beside one that is already running.
void RefuseBesideARunningSystem()
{
    if (Process.GetProcessesByName("KungFood.AppHost").Length > 0)
        throw new CakeException(
            "An AppHost system is running. Stop it, then run this target again."
        );
}

Task("Restore").Does(() => Run("dotnet", $"restore {solution}"));

Task("Build")
    .Description("Builds the solution. 0 warnings; a Release build fails on unformatted C#.")
    .IsDependentOn("Restore")
    .Does(() => Run("dotnet", $"build {solution} --no-restore --configuration {configuration}"));

foreach (var tier in plainTiers)
{
    var task = Task(tier.Target).Does(() => Test(tier.Project, tier.Results));
    // The architecture tests read every project's restored package graph.
    if (tier.Target == "Test-Architecture")
        task.IsDependentOn("Restore");
}

// These two tiers must never reach a real cloud account, so the machine's AWS credentials are hidden from them.
var withoutCloudCredentials = new Dictionary<string, string?>
{
    ["AWS_PROFILE"] = null,
    ["AWS_SHARED_CREDENTIALS_FILE"] = IsRunningOnWindows() ? "NUL" : "/dev/null",
    ["AWS_CONFIG_FILE"] = IsRunningOnWindows() ? "NUL" : "/dev/null",
    ["AWS_EC2_METADATA_DISABLED"] = "true",
};

Task("Test-Models").Does(() => Test("KungFood.Models.Tests", "models", withoutCloudCredentials));

Task("Test-Web")
    .Description(
        "API host in process. --update-golden rewrites src/web/openapi.json (fails once on purpose)."
    )
    .Does(() =>
    {
        var environment = new Dictionary<string, string?>(withoutCloudCredentials);
        if (HasArgument("update-golden"))
            environment["UPDATE_GOLDEN"] = "1";
        Test("KungFood.Web.Tests", "web-host", environment);
    });

Task("Web-Install").Description("npm ci in src/web.").Does(() => Npm("ci"));

Task("Web-Checks")
    .Description("Lint, typecheck, build, the check:* scripts and Vitest in src/web.")
    .IsDependentOn("Web-Install")
    .Does(() =>
    {
        foreach (var script in webChecks)
            Npm($"run {script}");
    });

Task("Generate-Api")
    .Description("Regenerates the web app's API client from src/web/openapi.json.")
    .IsDependentOn("Web-Install")
    .Does(() => Npm("run generate:api"));

Task("Docs-Install").Description("npm ci in doc/site.").Does(() => Npm("ci", site));

Task("Docs-Build")
    .Description(
        "Typechecks and builds the documentation site to doc/site/build. Broken links fail it."
    )
    .IsDependentOn("Docs-Install")
    .Does(() =>
    {
        Npm("run typecheck", site);
        Npm("run build", site);
    });

Task("Docs-Serve")
    .Description("Starts the documentation site's dev server.")
    .IsDependentOn("Docs-Install")
    .Does(() => Npm("start", site));

Task("Generate-Problems")
    .Description("Rewrites doc/problems.md from src/KungFood.Web/Problems/Problems.cs.")
    .Does(() =>
        Test(
            "KungFood.Web.Tests",
            "problems",
            new Dictionary<string, string?>(withoutCloudCredentials) { ["UPDATE_PROBLEMS"] = "1" },
            "--treenode-filter /*/*/ProblemsDocument/*"
        )
    );

Task("Generate-Config")
    .Description(
        "Rewrites doc/site/docs/configuration/reference.md from the settings classes and the AppHost."
    )
    .Does(() =>
        Test(
            "KungFood.Web.Tests",
            "config",
            new Dictionary<string, string?>(withoutCloudCredentials) { ["UPDATE_CONFIG"] = "1" },
            "--treenode-filter /*/*/ConfigurationDocument/*"
        )
    );

// The API's Wolverine handler code, written as source for the Production start (ADR 0066). Not committed.
Task("Generate-Code")
    .Description(
        "Writes the pre-generated Wolverine handler code to src/KungFood.Web/Internal/Generated."
    )
    .IsDependentOn("Restore")
    .Does(() =>
    {
        var generated = root.Combine(api).Combine("Internal");
        if (DirectoryExists(generated))
            DeleteDirectory(
                generated,
                new DeleteDirectorySettings { Recursive = true, Force = true }
            );
        Run("dotnet", $"build {api} --no-restore --configuration {configuration}");
        // The command builds the host and writes code; it starts no service and reaches no database.
        Run(
            "dotnet",
            $"run --project {api} --no-build --no-launch-profile --configuration {configuration} -- codegen write",
            environment: new Dictionary<string, string?>
            {
                ["ConnectionStrings__kungfood"] = "Host=localhost;Database=kungfood",
                ["Passkeys__ServerDomain"] = "localhost",
                ["Passkeys__Origins__0"] = "http://localhost",
                ["OAuth__KeySecret"] = "a placeholder that only the code generator sees",
                ["DataProtection__KeySecret"] = "a placeholder that only the code generator sees",
            }
        );
    });

Task("Publish-Web")
    .Description(
        "Publishes the API with its web app and pre-generated handler code to artifacts/web."
    )
    .IsDependentOn("Generate-Code")
    .Does(() =>
        Run(
            "dotnet",
            $"publish {api} --no-restore --configuration Release --output artifacts/web -p:PregeneratedWolverine=true"
        )
    );

// The images a deploy runs: the API with its web app, and the migrator that runs before it (ADR 0107).
(string Project, string Name, string Description)[] images =
[
    (api, "kung-food", "The Kung Food API with its web app."),
    (
        "src/KungFood.Migrator",
        "kung-food-migrator",
        "Brings the Kung Food database up to date. Runs to completion before the API starts."
    ),
];

// The UTC date, then GitHub's run number for the workflow; 0 on a machine.
string ImageTag()
{
    var buildNumber = Argument(
        "build-number",
        EnvironmentVariable("GITHUB_RUN_NUMBER") is { Length: > 0 } run ? run : "0"
    );
    return $"{DateTime.UtcNow:yyyy.MM.dd}.{buildNumber}";
}

Task("Image-Tag")
    .Description(
        "Prints the tag Publish-Images would give the images now; in a GitHub workflow, also sets the step output tag."
    )
    .Does(() =>
    {
        var tag = ImageTag();
        Information(tag);
        if (EnvironmentVariable("GITHUB_OUTPUT") is { Length: > 0 } output)
            System.IO.File.AppendAllLines(output, [$"tag={tag}"]);
    });

Task("Publish-Images")
    .Description(
        "Builds the API and migrator images, tagged <yyyy.MM.dd>.<build number>, or --tag. --registry and --repository-prefix push them; without, they go to the local Docker."
    )
    .IsDependentOn("Generate-Code")
    .Does(() =>
    {
        var tag = Argument("tag", "") is { Length: > 0 } given ? given : ImageTag();
        var registry = Argument("registry", "");
        // Registries take lower-case repository names only; a GitHub owner may have capitals.
        var prefix = Argument("repository-prefix", "").ToLowerInvariant();

        var published = new List<string>();
        foreach (var image in images)
        {
            var repository = prefix.Length > 0 ? $"{prefix}/{image.Name}" : image.Name;
            var target = registry.Length > 0 ? $"-p:ContainerRegistry={registry} " : "";
            // PublishRepositoryUrl labels the image with the repository and commit, which links a GitHub package to its repository.
            Run(
                "dotnet",
                $"publish {image.Project} --configuration Release -t:PublishContainer -p:PregeneratedWolverine=true -p:PublishRepositoryUrl=true "
                    + $"{target}-p:ContainerRepository={repository} -p:ContainerImageTag={tag} -p:ContainerVersion={tag} "
                    + $"\"-p:ContainerTitle={image.Name}\" \"-p:ContainerDescription={image.Description}\""
            );
            published.Add(
                registry.Length > 0 ? $"{registry}/{repository}:{tag}" : $"{repository}:{tag}"
            );
        }

        foreach (var reference in published)
            Information($"Published {reference}");
        if (EnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
            System.IO.File.AppendAllLines(
                summary,
                ["## Images", "", .. published.Select(reference => $"- `{reference}`"), ""]
            );
    });

Task("Test-Integration")
    .Description("Real Postgres and blob store. Needs Docker and no running system.")
    .IsDependentOn("Web-Install")
    .IsDependentOn("Generate-Code")
    .Does(() =>
    {
        RefuseBesideARunningSystem();
        // The API the AppHost starts builds with the generated code, so one test can start it in Production.
        Test(
            "KungFood.Integration.Tests",
            "integration",
            new Dictionary<string, string?> { ["PregeneratedWolverine"] = "true" }
        );
    });

Task("Install-Browser")
    .Description(
        "Chromium for the acceptance tier. --with-deps also installs its system packages (bare Linux)."
    )
    .Does(() =>
    {
        var project = "tests/KungFood.Acceptance";
        Run(
            "dotnet",
            $"build {project} --configuration {configuration} --nologo --verbosity quiet"
        );
        var deps = HasArgument("with-deps") ? "--with-deps " : "";
        Run("pwsh", $"{project}/bin/{configuration}/net11.0/playwright.ps1 install {deps}chromium");
    });

Task("Test-Acceptance")
    .Description(
        "Gherkin journeys in a browser. Needs Docker, Install-Browser once, and no running system."
    )
    .IsDependentOn("Web-Install")
    .Does(() =>
    {
        RefuseBesideARunningSystem();
        Test("KungFood.Acceptance", "acceptance");
    });

var fast = Task("Test-Fast").Description("Every test tier that needs no Docker.");
foreach (var tier in plainTiers)
    fast.IsDependentOn(tier.Target);
fast.IsDependentOn("Test-Models").IsDependentOn("Test-Web");

Task("Test-Docker")
    .Description("Integration, then Acceptance. One after the other, never together.")
    .IsDependentOn("Test-Integration")
    .IsDependentOn("Test-Acceptance");

Task("Default")
    .Description("Build, the tiers without Docker, and the web checks.")
    .IsDependentOn("Build")
    .IsDependentOn("Test-Fast")
    .IsDependentOn("Web-Checks");

Task("All")
    .Description("Everything CI runs.")
    .IsDependentOn("Default")
    .IsDependentOn("Docs-Build")
    .IsDependentOn("Test-Docker");

Task("Run")
    .Description("Starts the system with the AppHost.")
    .Does(() => Run("dotnet", "run --project src/KungFood.AppHost"));

RunTarget(target);
