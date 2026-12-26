#:sdk Cake.Sdk@7.1.0

using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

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
    ("Test-YtDlp", "KungFood.YtDlp.Tests", "yt-dlp"),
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

var downloadsFile = root.CombineWithFilePath("src/KungFood.Domain/Data/downloads.json");
var downloads = root.Combine("artifacts/downloads");

Task("Download-Data")
    .Description(
        "Fetches the downloads in src/KungFood.Domain/Data/downloads.json into artifacts/downloads, checking each SHA-256."
    )
    .Does(() =>
    {
        using var list = JsonDocument.Parse(System.IO.File.ReadAllText(downloadsFile.FullPath));
        using var client = new HttpClient();
        foreach (var entry in list.RootElement.EnumerateArray())
        {
            var name = entry.GetProperty("name").GetString()!;
            var url = entry.GetProperty("url").GetString()!;
            var expected = entry.GetProperty("sha256").GetString()!.ToLowerInvariant();
            var folder = downloads.Combine(name).FullPath;
            var marker = System.IO.Path.Combine(folder, ".sha256");
            if (
                System.IO.File.Exists(marker)
                && System.IO.File.ReadAllText(marker).Trim() == expected
            )
            {
                Information($"{name}: already downloaded.");
                continue;
            }
            Information($"{name}: downloading {url}");
            var bytes = client.GetByteArrayAsync(url).GetAwaiter().GetResult();
            var actual = Convert.ToHexStringLower(SHA256.HashData(bytes));
            if (actual != expected)
                throw new CakeException(
                    $"{name}: the download has SHA-256 {actual}, not the {expected} in downloads.json. Nothing was kept."
                );
            if (System.IO.Directory.Exists(folder))
                System.IO.Directory.Delete(folder, recursive: true);
            System.IO.Directory.CreateDirectory(folder);
            using (var zip = new ZipArchive(new MemoryStream(bytes)))
                zip.ExtractToDirectory(folder);
            System.IO.File.WriteAllText(marker, expected + "\n");
            Information($"{name}: unpacked into {folder}");
        }
    });

Task("Generate-FoodData")
    .Description(
        "Download-Data, then rewrites food-weights.json and food-nutrients.json from the USDA SR Legacy files."
    )
    .IsDependentOn("Download-Data")
    .Does(() =>
    {
        var usda = downloads.Combine("usda-sr-legacy").FullPath;
        var foodCsv = System
            .IO.Directory.EnumerateFiles(usda, "food.csv", SearchOption.AllDirectories)
            .FirstOrDefault();
        if (foodCsv is null)
            throw new CakeException(
                $"No food.csv under {usda}. Delete it and run Download-Data again."
            );
        Run(
            "dotnet",
            $"run --project tools/food-weights --configuration {configuration} -- \"{System.IO.Path.GetDirectoryName(foodCsv)}\""
        );
    });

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

// Publishes both images and returns their references; without a registry they go to the local Docker.
List<string> PublishImages(string tag, string registry, string prefix)
{
    var published = new List<string>();
    foreach (var image in images)
    {
        var repository = prefix.Length > 0 ? $"{prefix}/{image.Name}" : image.Name;
        var target = registry.Length > 0 ? $"-p:ContainerRegistry={registry} " : "";
        // PublishRepositoryUrl labels the image with the repository and commit, which links a GitHub package to its repository.
        Run(
            "dotnet",
            $"publish {image.Project} --configuration Release -t:PublishContainer -p:PregeneratedWolverine=true -p:IncludeYtDlp=true -p:PublishRepositoryUrl=true "
                + $"{target}-p:ContainerRepository={repository} -p:ContainerImageTag={tag} -p:ContainerVersion={tag} "
                + $"\"-p:ContainerTitle={image.Name}\" \"-p:ContainerDescription={image.Description}\""
        );
        published.Add(
            registry.Length > 0 ? $"{registry}/{repository}:{tag}" : $"{repository}:{tag}"
        );
    }
    return published;
}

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

        var published = PublishImages(tag, registry, prefix);

        foreach (var reference in published)
            Information($"Published {reference}");
        if (EnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
            System.IO.File.AppendAllLines(
                summary,
                ["## Images", "", .. published.Select(reference => $"- `{reference}`"), ""]
            );
    });

var chart = "deploy/helm/kung-food";

// 2026.12.21.2 becomes 2026.1221.2: SemVer takes three numbers and no leading zeros, and a later tag stays the higher version.
string ChartVersion(string tag)
{
    var parts = System.Text.RegularExpressions.Regex.Match(
        tag,
        @"^(\d{4})\.(\d{2})\.(\d{2})\.(0|[1-9]\d*)$"
    );
    if (!parts.Success)
        throw new CakeException($"The image tag '{tag}' is not <yyyy.MM.dd>.<build number>.");
    return $"{parts.Groups[1].Value}.{int.Parse(parts.Groups[2].Value + parts.Groups[3].Value)}.{parts.Groups[4].Value}";
}

// Packages the chart with its dependency, to run the images of that tag by default, and returns the archive.
FilePath PackageChart(string tag)
{
    var version = ChartVersion(tag);
    var folder = root.Combine("artifacts/chart");
    EnsureDirectoryExists(folder);
    Run("helm", $"dependency update {chart}");
    Run(
        "helm",
        $"package {chart} --version {version} --app-version {tag} --destination {folder.FullPath}"
    );
    return folder.CombineWithFilePath($"kung-food-{version}.tgz");
}

Task("Publish-Chart")
    .Description(
        "Packages deploy/helm/kung-food into artifacts/chart for the images of --tag, or of <yyyy.MM.dd>.<build number>. --registry and --repository-prefix push it to <registry>/<prefix>/charts, after helm registry login; --plain-http for a local registry."
    )
    .Does(() =>
    {
        var archive = PackageChart(
            Argument("tag", "") is { Length: > 0 } given ? given : ImageTag()
        );
        var registry = Argument("registry", "");
        if (registry.Length == 0)
        {
            Information($"Packaged {archive}");
            return;
        }

        var prefix = Argument("repository-prefix", "").ToLowerInvariant();
        var repository = prefix.Length > 0 ? $"{registry}/{prefix}/charts" : $"{registry}/charts";
        var plainHttp = HasArgument("plain-http") ? " --plain-http" : "";
        Run("helm", $"push {archive} oci://{repository}{plainHttp}");

        var version = archive.GetFilenameWithoutExtension().FullPath["kung-food-".Length..];
        var reference = $"oci://{repository}/kung-food --version {version}";
        Information($"Published {reference}");
        if (EnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
            System.IO.File.AppendAllLines(summary, ["## Chart", "", $"- `{reference}`", ""]);
    });

// Lists the images and chart of a tag on a GitHub release, with the pull requests merged since the last one (ADR 0201).
Task("Publish-Release")
    .Description(
        "Creates the GitHub release of --tag on the commit checked out, naming what Publish-Images and Publish-Chart pushed with the same --registry and --repository-prefix. Needs the GitHub CLI, signed in."
    )
    .Does(() =>
    {
        var tag = Argument<string>("tag");
        var registry = Argument<string>("registry");
        var prefix = Argument<string>("repository-prefix").ToLowerInvariant();

        var exists = StartProcess(
            "gh",
            new ProcessSettings { Arguments = $"release view {tag}", Silent = true }
        );
        if (exists == 0)
        {
            Information($"The release {tag} is already there.");
            return;
        }

        var notes = root.Combine("artifacts").CombineWithFilePath("release-notes.md");
        EnsureDirectoryExists(notes.GetDirectory());
        System.IO.File.WriteAllLines(
            notes.FullPath,
            [
                "## Images",
                "",
                .. images.Select(image => $"- `{registry}/{prefix}/{image.Name}:{tag}`"),
                "",
                "## Helm chart",
                "",
                $"- `oci://{registry}/{prefix}/charts/kung-food --version {ChartVersion(tag)}`",
                "",
            ]
        );
        StartProcess(
            "git",
            new ProcessSettings { Arguments = "rev-parse HEAD", RedirectStandardOutput = true },
            out var commit
        );
        // GitHub writes the list of pull requests after the notes in the file.
        Run(
            "gh",
            $"release create {tag} --target {commit.Single()} --title {tag} --latest --generate-notes --notes-file {notes.FullPath}"
        );
    });

// Waits for /health, which means the database and the bucket answer, then checks the web app and the OAuth issuer.
// The site is reached at address under the origin's host name, as through a proxy.
async System.Threading.Tasks.Task CheckTheSiteAnswers(Uri address, string origin)
{
    using var http = new HttpClient { BaseAddress = address };
    http.DefaultRequestHeaders.Host = new Uri(origin).Authority;
    var deadline = DateTime.UtcNow.AddMinutes(2);
    while (true)
    {
        try
        {
            if ((await http.GetAsync("/health")).IsSuccessStatusCode)
                break;
        }
        catch (HttpRequestException) { }
        if (DateTime.UtcNow > deadline)
            throw new CakeException("The API's /health did not answer 200 within 2 minutes.");
        await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(2));
    }

    var page = await http.GetAsync("/");
    if (!page.IsSuccessStatusCode || page.Content.Headers.ContentType?.MediaType != "text/html")
        throw new CakeException(
            $"/ answered {(int)page.StatusCode} {page.Content.Headers.ContentType}, not the web app."
        );

    using var metadata = JsonDocument.Parse(
        await http.GetStringAsync("/.well-known/oauth-authorization-server")
    );
    var issuer = metadata.RootElement.GetProperty("issuer").GetString()?.TrimEnd('/');
    if (issuer != origin)
        throw new CakeException($"The OAuth issuer is {issuer}, not {origin}.");
}

// deploy/compose.yaml run with images of this commit, so the self-hosting guide cannot drift from the code (ADR 0118).
Task("Test-Compose")
    .Description(
        "Builds the images, starts deploy/compose.yaml with them, checks the API answers, then removes it all. Needs Docker."
    )
    .IsDependentOn("Generate-Code")
    .Does(async () =>
    {
        const string tag = "compose-check";
        const string origin = "http://localhost:18080";
        foreach (var reference in PublishImages(tag, "", ""))
            Run("docker", $"tag {reference} ghcr.io/chrisdrobison/{reference}");

        string Secret() =>
            Convert
                .ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
                .ToLowerInvariant();
        var folder = root.Combine("artifacts/compose-check");
        EnsureDirectoryExists(folder);
        var envFile = folder.CombineWithFilePath(".env");
        System.IO.File.WriteAllLines(
            envFile.FullPath,
            [
                $"KUNG_FOOD_TAG={tag}",
                "KUNG_FOOD_HOST=localhost",
                $"KUNG_FOOD_ORIGIN={origin}",
                "KUNG_FOOD_PORT=127.0.0.1:18080",
                $"POSTGRES_PASSWORD={Secret()}",
                $"KUNGFOOD_APP_PASSWORD={Secret()}",
                $"BLOB_ACCESS_KEY={Secret()[..20]}",
                $"BLOB_SECRET_KEY={Secret()}",
                $"OAUTH_KEY_SECRET={Secret()}",
                $"DATA_PROTECTION_KEY_SECRET={Secret()}",
            ]
        );
        var compose =
            $"compose --project-name kung-food-check --file deploy/compose.yaml --env-file {envFile.FullPath}";

        try
        {
            // Returns once the migrator and the bucket job have succeeded and the API has started.
            Run("docker", $"{compose} up --detach");

            await CheckTheSiteAnswers(new Uri(origin), origin);
            // The PATH decides whether YouTube videos are read with it, so it is named without its folder.
            Run("docker", $"{compose} exec -T api yt-dlp --version");
            Information(
                "The compose file starts Kung Food: /health, / and the OAuth issuer are right."
            );
        }
        catch
        {
            StartProcess(
                "docker",
                new ProcessSettings
                {
                    Arguments = $"{compose} logs --no-color",
                    WorkingDirectory = root,
                }
            );
            throw;
        }
        finally
        {
            StartProcess(
                "docker",
                new ProcessSettings
                {
                    Arguments = $"{compose} down --volumes --remove-orphans",
                    WorkingDirectory = root,
                }
            );
        }
    });

// deploy/helm/kung-food, packaged as Publish-Chart does, installed on a throwaway k3s with images of this commit (ADR 0191).
Task("Test-Chart")
    .Description(
        "Builds the images, packages deploy/helm/kung-food, installs it with them on a k3s container, checks the API answers, then removes it all. Needs Docker and Helm."
    )
    .IsDependentOn("Generate-Code")
    .Does(async () =>
    {
        // No published tag has this date, so removing the check's images removes nothing else.
        const string tag = "2000.01.02.3";
        const string cluster = "kung-food-chart-check";
        const string site = "http://localhost:18081";
        const string kubernetesPort = "16443";
        var removeCluster = $"rm --force --volumes {cluster}";

        var images = PublishImages(tag, "", "");
        var package = PackageChart(tag);
        Run("helm", $"lint {package}");

        var folder = root.Combine("artifacts/chart-check");
        EnsureDirectoryExists(folder);
        // Every helm command that reaches a cluster names this file, so none reaches one of the machine's own.
        var kubeconfig = folder.CombineWithFilePath("kubeconfig").FullPath;

        void Kubectl(string arguments) => Run("docker", $"exec {cluster} kubectl {arguments}");
        void Helm(string arguments) => Run("helm", $"{arguments} --kubeconfig {kubeconfig}");
        void Install(string ns, string arguments) =>
            Helm(
                $"upgrade --install kung-food {package} --namespace {ns} --create-namespace --wait --timeout 8m "
                    + $"--set image.repository={images[0].Split(':')[0]} --set migratorImage.repository={images[1].Split(':')[0]} "
                    + $"--set image.pullPolicy=Never --set nodeSelector=null "
                    + $"--set ingress.enabled=true --set ingress.className=traefik --set ingress.tls.enabled=false {arguments}"
            );
        string Read(string tool, string arguments)
        {
            var code = StartProcess(
                tool,
                new ProcessSettings { Arguments = arguments, RedirectStandardOutput = true },
                out var lines
            );
            return code == 0
                ? string.Join('\n', lines)
                : throw new CakeException($"{tool} {arguments} ended with exit code {code}.");
        }
        // The generated secrets, and the signing key the server made on its first start and keeps sealed in the database.
        (string Secrets, string SigningKey) ReadWhatMustLast() =>
            (
                Read(
                    "docker",
                    $"exec {cluster} kubectl --namespace bundled get secret kung-food-secrets --output jsonpath={{.data}}"
                ),
                Read(
                    "docker",
                    $"exec {cluster} kubectl --namespace bundled exec kung-food-postgres-0 --container postgresql -- "
                        + "psql -U postgres -d kungfood -tAc \"SELECT * FROM \\\"OAuthSigningKeys\\\"\""
                )
            );
        async System.Threading.Tasks.Task CheckNothingWasLost((string, string SigningKey) before)
        {
            await CheckTheSiteAnswers(new Uri(site), site);
            if (before.SigningKey.Length == 0 || ReadWhatMustLast() != before)
                throw new CakeException("The generated secrets or the database are not the same.");
        }

        Information("Rendering what must be refused, and what makes no Secret.");
        if (
            StartProcess(
                "helm",
                new ProcessSettings
                {
                    Arguments = $"template kung-food {package} --set postgres.enabled=false",
                    Silent = true,
                }
            ) == 0
        )
            throw new CakeException("The chart renders with neither a Postgres nor its host.");
        if (
            Read("helm", $"template kung-food {package} --set secrets.create=false")
                .Contains("kind: Secret")
        )
            throw new CakeException("The chart makes a Secret with secrets.create=false.");

        StartProcess("docker", new ProcessSettings { Arguments = removeCluster, Silent = true });
        try
        {
            Run(
                "docker",
                $"run --detach --privileged --name {cluster} --publish 127.0.0.1:18081:80 --publish 127.0.0.1:{kubernetesPort}:6443 "
                    + "rancher/k3s:v1.37.4-k3s1 server --disable=metrics-server "
                    // A nearly full Docker disk would make the kubelet evict every pod.
                    + "--kubelet-arg=eviction-hard=nodefs.available<0%,imagefs.available<0%"
            );

            var deadline = DateTime.UtcNow.AddMinutes(2);
            while (
                StartProcess(
                    "docker",
                    new ProcessSettings
                    {
                        Arguments = $"exec {cluster} kubectl get serviceaccount default",
                        Silent = true,
                    }
                ) != 0
            )
            {
                if (DateTime.UtcNow > deadline)
                    throw new CakeException("k3s did not start within 2 minutes.");
                await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(2));
            }

            Run("docker", $"cp {cluster}:/etc/rancher/k3s/k3s.yaml {kubeconfig}");
            System.IO.File.WriteAllText(
                kubeconfig,
                System
                    .IO.File.ReadAllText(kubeconfig)
                    .Replace("127.0.0.1:6443", $"127.0.0.1:{kubernetesPort}")
            );

            var archive = folder.CombineWithFilePath("images.tar").FullPath;
            Run("docker", $"save --output {archive} {string.Join(' ', images)}");
            Run("docker", $"cp {archive} {cluster}:/tmp/images.tar");
            System.IO.File.Delete(archive);
            Run("docker", $"exec {cluster} ctr images import /tmp/images.tar");
            Run("docker", $"exec {cluster} rm /tmp/images.tar");
            Run("docker", $"rmi {string.Join(' ', images)}");

            Information("Installing with the chart's own Postgres and blob store.");
            var bundled = $"--set origin={site}";
            Install("bundled", bundled);
            await CheckTheSiteAnswers(new Uri(site), site);

            var before = ReadWhatMustLast();

            Information("Upgrading with a changed setting.");
            Install("bundled", $"{bundled} --set settings.OpenFoodFacts__Enabled=false");
            await CheckNothingWasLost(before);

            Information("Uninstalling and installing again on the volumes and the Secret it left.");
            Helm("uninstall kung-food --namespace bundled --wait");
            Install("bundled", bundled);
            await CheckNothingWasLost(before);

            Information("Installing with a Postgres outside the release: the first one's server.");
            Kubectl("create namespace external");
            Run(
                "docker",
                $"exec {cluster} sh -c \"kubectl --namespace bundled get secret kung-food-secrets --output jsonpath={{.data.postgres-password}} | base64 -d "
                    + "| kubectl --namespace external create secret generic database-owner --from-file=password=/dev/stdin\""
            );
            const string external = "http://external.localhost";
            Install(
                "external",
                $"--set host=external.localhost --set origin={external} --set postgres.enabled=false "
                    + "--set externalDatabase.host=kung-food-postgres.bundled.svc --set externalDatabase.database=external "
                    + "--set externalDatabase.ownerPasswordSecret.name=database-owner"
            );
            await CheckTheSiteAnswers(new Uri(site), external);
            if (
                Read("docker", $"exec {cluster} kubectl --namespace external get statefulsets --output name")
                    .Contains("postgres")
            )
                throw new CakeException("postgres.enabled=false still installed a Postgres.");

            Information(
                "The chart starts Kung Food with its own Postgres and with another: /health, / and the OAuth issuer are right."
            );
        }
        catch
        {
            foreach (
                var arguments in new[]
                {
                    "get pods --all-namespaces --output wide",
                    "get events --all-namespaces --sort-by=.lastTimestamp",
                    "logs --namespace bundled --all-containers --prefix --tail=200 --selector app.kubernetes.io/instance=kung-food",
                    "logs --namespace external --all-containers --prefix --tail=200 --selector app.kubernetes.io/instance=kung-food",
                }
            )
                StartProcess(
                    "docker",
                    new ProcessSettings { Arguments = $"exec {cluster} kubectl {arguments}" }
                );
            throw;
        }
        finally
        {
            StartProcess("docker", new ProcessSettings { Arguments = removeCluster });
        }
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
