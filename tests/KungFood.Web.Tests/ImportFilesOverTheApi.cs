using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Imports;
using KungFood.Web.Imports;
using TUnit.Assertions.Enums;
using static KungFood.Web.Tests.ImportApiFixtures;

namespace KungFood.Web.Tests;

/// <summary>
/// The file upload endpoint and nothing behind it: the multipart binding, the size limit at the edge and each refusal a handler can give.
/// Which bytes are a PDF, a Word file or a photo is tested on Postgres, in KungFood.Integration.Tests/Imports.
/// </summary>
public class ImportFilesOverTheApi
{
    private static readonly string FilesPath = $"{Root}/files";

    /// <summary>Answers every StartFileImport as given and keeps the commands it got.</summary>
    private static List<StartFileImport> CaptureStartFileImportCommands(
        EdgeOnlySite site,
        Result<Import> answer
    )
    {
        var got = new List<StartFileImport>();
        site.Bus.WhenInvokedMessageOf<StartFileImport>(c =>
            {
                got.Add(c);
                return true;
            })
            .RespondWith(answer);
        return got;
    }

    [Test]
    public async Task A_file_is_a_202_at_the_import_with_it_queued_and_named_and_its_name_and_bytes_reach_the_command()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var bytes = new byte[] { 1, 2, 3, 4 };
        var queued = CreateQueuedImport() with
        {
            SourceUrl = null,
            Kind = ImportSourceKind.File,
            FileName = "stew.pdf",
            Snapshot = CreatePageSnapshot(contentType: "application/pdf"),
        };
        site.Bus.WhenInvokedMessageOf<StartFileImport>(c =>
                c.Caller.HouseholdId == Household
                && c.Caller.AccountId == Sam
                && c.FileName == "stew.pdf"
                && c.Content.SequenceEqual(bytes)
            )
            .RespondWith(Result.Ok(queued));

        var response = await site.CreateClient(Sam)
            .PostAsync(FilesPath, ImportsOverTheApi.BuildUploadContent(bytes, "stew.pdf"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(response.Headers.Location!.AbsolutePath).IsEqualTo($"{Root}/{ImportId}");
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(detail.GetRawText())
            .IsEqualTo(
                $$"""{"id":"{{ImportId}}","url":null,"state":"Queued","startedBy":"{{Sam}}","startedAt":"2026-12-09T12:00:00+00:00","failure":null,"snapshot":{"finalUrl":null,"fetchedAt":"2026-12-09T12:00:00+00:00","sha256":"ab","contentType":"application/pdf","sizeBytes":3},"draft":null,"duplicates":[],"recipeId":null,"recipeDeletedAt":null,"kind":"File","text":null,"fileName":"stew.pdf","sourcePictures":0}"""
            );
    }

    [Test]
    [Arguments(
        ImportFileReason.Empty,
        "The file is empty. Choose a PDF, a Word .docx file, a photo or a Paprika export with a recipe in it."
    )]
    [Arguments(
        ImportFileReason.NotSupported,
        "Choose a PDF, a Word .docx file, a photo or a Paprika .paprikarecipes file."
    )]
    [Arguments(
        ImportFileReason.LegacyWord,
        "That is an old Word .doc file, or a Word file protected by a password. Remove the password, or open it in Word and save it as .docx or as a PDF, then choose that."
    )]
    public async Task A_file_that_cannot_be_imported_is_a_400_import_file_invalid_that_says_why(
        ImportFileReason reason,
        string detail
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        CaptureStartFileImportCommands(site, Result.Fail<Import>(new ImportFileInvalid(reason)));

        var response = await site.CreateClient(Sam)
            .PostAsync(FilesPath, ImportsOverTheApi.BuildUploadContent([1, 2, 3], "stew.pdf"));

        var problem = await AssertProblem(response, 400, "import-file-invalid");
        await Assert.That(problem.GetProperty("detail").GetString()).IsEqualTo(detail);
    }

    [Test]
    public async Task A_file_too_large_for_the_handler_is_a_413_import_file_too_large()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        CaptureStartFileImportCommands(site, Result.Fail<Import>(new ImportFileTooLarge()));

        var response = await site.CreateClient(Sam)
            .PostAsync(FilesPath, ImportsOverTheApi.BuildUploadContent([1, 2, 3], "stew.pdf"));

        var problem = await AssertProblem(response, 413, "import-file-too-large");
        await Assert
            .That(problem.GetProperty("detail").GetString())
            .IsEqualTo(ImportFileSizeLimitAttribute.TooLargeDetail);
    }

    [Test]
    public async Task A_missing_part_and_an_empty_part_reach_the_command_as_no_content()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var got = CaptureStartFileImportCommands(
            site,
            Result.Fail<Import>(new ImportFileInvalid(ImportFileReason.Empty))
        );

        await site.CreateClient(Sam)
            .PostAsync(
                FilesPath,
                new MultipartFormDataContent { { new StringContent("x"), "other" } }
            );
        await site.CreateClient(Sam)
            .PostAsync(FilesPath, ImportsOverTheApi.BuildUploadContent([], "stew.pdf"));

        await Assert
            .That(got.Select(c => c.Content.Length))
            .IsEquivalentTo([0, 0], CollectionOrdering.Matching);
        await Assert.That(got[0].FileName).IsNull();
        await Assert.That(got[1].FileName).IsEqualTo("stew.pdf");
    }

    [Test]
    public async Task A_file_over_ten_megabytes_reaches_the_command_because_a_paprika_file_may_be_larger()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var got = CaptureStartFileImportCommands(
            site,
            Result.Fail<Import>(new ImportFileTooLarge())
        );

        await site.CreateClient(Sam)
            .PostAsync(
                FilesPath,
                ImportsOverTheApi.BuildUploadContent(
                    new byte[ImportRules.FileMaxBytes + 1],
                    "stew.pdf"
                )
            );

        await Assert.That(got.Single().Content.LongLength).IsEqualTo(ImportRules.FileMaxBytes + 1);
    }

    [Test]
    public async Task A_request_declaring_a_body_over_the_limit_is_a_413_before_it_is_read()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var got = CaptureStartFileImportCommands(site, Result.Ok(CreateQueuedImport()));

        var response = await site.CreateClient(Sam)
            .PostAsync(
                FilesPath,
                ImportsOverTheApi.BuildUploadContent(
                    new byte[PaprikaRules.FileMaxBytes + 2 * ImportFileSizeLimitAttribute.Framing],
                    "stew.pdf"
                )
            );

        var problem = await AssertProblem(response, 413, "import-file-too-large");
        await Assert
            .That(problem.GetProperty("detail").GetString())
            .IsEqualTo(ImportFileSizeLimitAttribute.TooLargeDetail);
        await Assert.That(got).IsEmpty();
    }
}
