using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Imports;
using static KungFood.Web.Tests.ImportApiFixtures;

namespace KungFood.Web.Tests;

/// <summary>
/// The Drive endpoints and nothing behind them: the route, the JSON binding, the settings and each refusal the handler can give. What
/// Drive's answers turn into is tested on the whole system in KungFood.Integration.Tests/Imports/ImportingFromGoogleDrive.
/// </summary>
public class ImportDriveFilesOverTheApi
{
    private static readonly string DrivePath = $"{Root}/drive";

    private static EdgeOnlySite CreateDriveSite()
    {
        var site = new EdgeOnlySite(importsFromDrive: true);
        site.AddMember(Sam, Household);
        return site;
    }

    private static List<StartDriveImport> CaptureStartDriveImportCommands(
        EdgeOnlySite site,
        Result<Import> answer
    )
    {
        var got = new List<StartDriveImport>();
        site.Bus.WhenInvokedMessageOf<StartDriveImport>(c =>
            {
                got.Add(c);
                return true;
            })
            .RespondWith(answer);
        return got;
    }

    [Test]
    public async Task A_picked_file_is_a_202_at_the_import_and_its_id_and_token_reach_the_command()
    {
        using var site = CreateDriveSite();
        var queued = CreateQueuedImport() with
        {
            SourceUrl = null,
            Kind = ImportSourceKind.File,
            FileName = "stew.docx",
            DriveFileId = "1AbC_d-9",
            Snapshot = CreatePageSnapshot(contentType: "application/pdf"),
        };
        var got = CaptureStartDriveImportCommands(site, Result.Ok(queued));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(DrivePath, new { fileId = "1AbC_d-9", accessToken = "a-token" });

        await Assert.That((int)response.StatusCode).IsEqualTo(202);
        await Assert.That(response.Headers.Location!.AbsolutePath).IsEqualTo($"{Root}/{ImportId}");
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(detail.GetProperty("driveFileId").GetString()).IsEqualTo("1AbC_d-9");
        var command = got.Single();
        await Assert.That(command.Caller.HouseholdId).IsEqualTo(Household);
        await Assert.That(command.Caller.AccountId).IsEqualTo(Sam);
        await Assert.That(command.FileId).IsEqualTo("1AbC_d-9");
        await Assert.That(command.AccessToken).IsEqualTo("a-token");
    }

    [Test]
    [Arguments(
        typeof(DriveFileUnavailable),
        404,
        "drive-file-unavailable",
        "This file is not in your Google Drive, or Kung Food was not allowed to open it. Pick it again."
    )]
    [Arguments(
        typeof(DriveAccessExpired),
        400,
        "drive-access-expired",
        "Google Drive did not accept the permission. Choose the files again."
    )]
    [Arguments(
        typeof(DriveUnavailable),
        502,
        "drive-unavailable",
        "Google Drive did not answer. Try again in a moment."
    )]
    public async Task Each_refusal_from_drive_is_its_own_problem_with_the_sentence_the_page_shows(
        Type error,
        int status,
        string slug,
        string detail
    )
    {
        using var site = CreateDriveSite();
        CaptureStartDriveImportCommands(
            site,
            Result.Fail<Import>((IError)Activator.CreateInstance(error)!)
        );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(DrivePath, new { fileId = "abc", accessToken = "a-token" });

        var problem = await AssertProblem(response, status, slug);
        await Assert.That(problem.GetProperty("detail").GetString()).IsEqualTo(detail);
    }

    [Test]
    public async Task Without_a_file_or_a_token_the_command_gets_empty_text()
    {
        using var site = CreateDriveSite();
        var got = CaptureStartDriveImportCommands(
            site,
            Result.Fail<Import>(new DriveFileUnavailable())
        );

        await site.CreateClient(Sam).PostAsJsonAsync(DrivePath, new { });

        await Assert.That(got.Single().FileId).IsEqualTo("");
        await Assert.That(got.Single().AccessToken).IsEqualTo("");
    }

    [Test]
    public async Task A_server_without_drive_answers_404_drive_not_configured_and_asks_nobody()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var got = CaptureStartDriveImportCommands(site, Result.Ok(CreateQueuedImport()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(DrivePath, new { fileId = "abc", accessToken = "a-token" });
        var settings = await site.CreateClient(Sam).GetAsync("/api/import-sources/google-drive");

        await AssertProblem(response, 404, "drive-not-configured");
        await AssertProblem(settings, 404, "drive-not-configured");
        await Assert.That(got).IsEmpty();
    }

    [Test]
    public async Task A_signed_out_request_cannot_read_the_drive_settings()
    {
        using var site = CreateDriveSite();

        var response = await site.CreateClient().GetAsync("/api/import-sources/google-drive");

        await Assert.That((int)response.StatusCode).IsEqualTo(401);
    }

    [Test]
    [Arguments("GoogleDrive:ApiKey", "a-key")]
    [Arguments("GoogleDrive:AppId", "123456789012")]
    public async Task A_key_without_an_app_id_or_the_reverse_stops_the_host(
        string key,
        string value
    )
    {
        using var site = new StubbedWebRootSite().WithWebHostBuilder(builder =>
            builder.UseSetting(key, value)
        );

        await Assert.That(() => site.CreateClient()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task An_api_base_that_is_neither_https_nor_loopback_http_stops_the_host()
    {
        using var site = new StubbedWebRootSite().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Google:ClientId", "client.apps.example");
            builder.UseSetting("Google:ClientSecret", "a-secret");
            builder.UseSetting("GoogleDrive:ApiKey", "a-key");
            builder.UseSetting("GoogleDrive:AppId", "123456789012");
            builder.UseSetting("GoogleDrive:ApiBase", "http://drive.example.com");
        });

        await Assert.That(() => site.CreateClient()).Throws<InvalidOperationException>();
    }
}
