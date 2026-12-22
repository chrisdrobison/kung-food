using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Archives;
using KungFood.Application.Households;
using KungFood.Domain.Archives;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Web.Archives;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Wolverine;
using Wolverine.Tracking;
using LiveArchiveRestoresController = KungFood.Web.Controllers.ArchiveRestoresController;

namespace KungFood.Web.Tests;

/// <summary>
/// The archive endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What a restore does
/// is tested on Postgres, in KungFood.Integration.Tests/Archives.
/// </summary>
public class ArchiveRestoresOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid RestoreId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Root = $"/api/households/{Household}/archive-restores";

    private static EdgeOnlySite CreateSite()
    {
        var site = new EdgeOnlySite();
        site.AddMember(Sam, Household);
        return site;
    }

    private static ArchiveRestore CreateArchiveRestore(
        ArchiveRestoreStatus status = ArchiveRestoreStatus.Queued,
        ArchiveProblem? failure = null,
        ArchiveRestoreSummary? summary = null,
        int total = 0,
        int done = 0
    ) =>
        new(
            RestoreId,
            Sam,
            Day,
            "kung-food.zip",
            1234,
            status,
            status is ArchiveRestoreStatus.Queued or ArchiveRestoreStatus.Running
                ? new BlobId(Guid.NewGuid())
                : null,
            total,
            done,
            status is ArchiveRestoreStatus.Done or ArchiveRestoreStatus.Failed
                ? Day.AddMinutes(1)
                : null,
            failure,
            summary
        );

    private static MultipartFormDataContent BuildUploadContent(
        byte[] bytes,
        string name = "kung-food.zip"
    ) => new() { { new ByteArrayContent(bytes), "file", name } };

    /// <summary>Answers every StartArchiveRestore as given and keeps the commands it got.</summary>
    private static List<StartArchiveRestore> CaptureStartArchiveRestoreCommands(
        EdgeOnlySite site,
        Result<ArchiveRestore> answer
    )
    {
        var got = new List<StartArchiveRestore>();
        site.Bus.WhenInvokedMessageOf<StartArchiveRestore>(c =>
            {
                got.Add(c);
                return true;
            })
            .RespondWith(answer);
        return got;
    }

    private static async Task<JsonElement> GetRestoreJsonAsync(ArchiveRestore restore)
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<GetArchiveRestore>(q => q.RestoreId == RestoreId)
            .RespondWith(Result.Ok(restore));

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/{RestoreId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Test]
    public async Task A_started_restore_is_a_202_at_its_address_with_the_queued_restore_and_the_file_reaching_the_command()
    {
        using var site = CreateSite();
        var zip = new byte[] { 1, 2, 3, 4 };
        site.Bus.WhenInvokedMessageOf<StartArchiveRestore>(c =>
                c.Caller.HouseholdId == Household
                && c.Caller.AccountId == Sam
                && c.FileName == "backup.zip"
                && c.Content.SequenceEqual(zip)
            )
            .RespondWith(Result.Ok(CreateArchiveRestore()));

        var response = await site.CreateClient(Sam)
            .PostAsync(Root, BuildUploadContent(zip, "backup.zip"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(response.Headers.Location!.AbsolutePath).IsEqualTo($"{Root}/{RestoreId}");
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(detail.GetRawText())
            .IsEqualTo(
                $$$"""{"id":"{{{RestoreId}}}","state":"Queued","startedAt":"2026-12-09T12:00:00+00:00","recipesTotal":0,"recipesDone":0,"fileName":"kung-food.zip"}"""
            );
    }

    [Test]
    public async Task A_missing_part_and_an_empty_part_reach_the_command_as_no_content()
    {
        using var site = CreateSite();
        var got = CaptureStartArchiveRestoreCommands(
            site,
            Result.Fail<ArchiveRestore>(new ArchiveRefused(ArchiveProblem.Empty))
        );

        await site.CreateClient(Sam)
            .PostAsync(Root, new MultipartFormDataContent { { new StringContent("x"), "other" } });
        await site.CreateClient(Sam).PostAsync(Root, BuildUploadContent([]));

        await Assert.That(got.Select(c => c.Content.Length)).IsEquivalentTo([0, 0]);
        await Assert.That(got.First().FileName).IsNull();
    }

    [Test]
    [Arguments(
        ArchiveProblem.Empty,
        "The file is empty. Choose the zip that Download everything made."
    )]
    [Arguments(
        ArchiveProblem.NotAZip,
        "That is not a zip file, or it is damaged. Choose the zip that Download everything made."
    )]
    [Arguments(
        ArchiveProblem.NotAKungFoodArchive,
        "That zip is not a Kung Food archive. Choose the zip that Download everything made. Do not unzip it or change what is in it."
    )]
    [Arguments(
        ArchiveProblem.TooManyEntries,
        "That zip holds more than 10,000 files, more than a Kung Food archive does."
    )]
    [Arguments(
        ArchiveProblem.EntryTooLarge,
        "A file in that zip is larger than 20 MB once unpacked."
    )]
    [Arguments(ArchiveProblem.TooMuchData, "That zip is larger than 256 MB once unpacked.")]
    [Arguments(
        ArchiveProblem.TooCompressed,
        "A file in that zip unpacks to far more than its size in the zip, so the archive was refused."
    )]
    [Arguments(
        ArchiveProblem.UnsafeEntryName,
        "That zip holds a file whose path leads outside the archive, so it was refused."
    )]
    [Arguments(ArchiveProblem.DuplicateEntry, "That zip holds two files with the same name.")]
    [Arguments(
        ArchiveProblem.Unexpected,
        "The archive could not be read all the way through. Try again: recipes that were already added are not added twice."
    )]
    public async Task An_archive_the_handler_refuses_is_a_400_archive_invalid_with_a_sentence_for_the_reason(
        ArchiveProblem problem,
        string sentence
    )
    {
        using var site = CreateSite();
        CaptureStartArchiveRestoreCommands(
            site,
            Result.Fail<ArchiveRestore>(new ArchiveRefused(problem))
        );

        var response = await site.CreateClient(Sam).PostAsync(Root, BuildUploadContent([1, 2, 3]));

        var body = await AssertProblem(response, 400, "archive-invalid");
        await Assert.That(body.GetProperty("detail").GetString()).IsEqualTo(sentence);
    }

    [Test]
    public async Task An_archive_the_handler_finds_too_large_is_a_413_archive_too_large()
    {
        using var site = CreateSite();
        CaptureStartArchiveRestoreCommands(
            site,
            Result.Fail<ArchiveRestore>(new ArchiveRefused(ArchiveProblem.TooLarge))
        );

        var response = await site.CreateClient(Sam).PostAsync(Root, BuildUploadContent([1, 2, 3]));

        var body = await AssertProblem(response, 413, "archive-too-large");
        await Assert
            .That(body.GetProperty("detail").GetString())
            .IsEqualTo(
                "The file is larger than 100 MB. Choose the zip that Download everything made."
            );
    }

    [Test]
    public async Task A_file_declared_over_the_size_cap_is_a_413_before_the_command_is_sent()
    {
        var bus = new TestMessageContext();
        var file = new FormFile(
            new MemoryStream(),
            0,
            ArchiveRules.UploadMaxBytes + 1,
            "file",
            "big.zip"
        );

        var refused = await CreateController(bus).Start(Household, file, CancellationToken.None);

        var response = (ObjectResult)refused.Result!;
        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status413PayloadTooLarge);
        await Assert
            .That(((ProblemDetails)response.Value!).Type)
            .IsEqualTo("urn:kungfood:problem:archive-too-large");
        await Assert.That(bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task A_request_declaring_a_body_over_the_limit_is_refused_before_it_is_read_and_one_within_passes()
    {
        var over = CreateFilterContext(ArchiveSizeLimitAttribute.BodyLimit + 1);
        var within = CreateFilterContext(1024);

        new ArchiveSizeLimitAttribute().OnResourceExecuting(over);
        new ArchiveSizeLimitAttribute().OnResourceExecuting(within);

        var response = (ObjectResult)over.Result!;
        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status413PayloadTooLarge);
        await Assert
            .That(((ProblemDetails)response.Value!).Type)
            .IsEqualTo("urn:kungfood:problem:archive-too-large");
        await Assert.That(within.Result).IsNull();
    }

    [Test]
    public async Task The_upload_is_read_with_asynchronous_reads_only()
    {
        var bus = new TestMessageContext();
        var zip = new byte[] { 9, 8, 7 };
        bus.WhenInvokedMessageOf<StartArchiveRestore>(c => c.Content.SequenceEqual(zip))
            .RespondWith(Result.Ok(CreateArchiveRestore()));
        var file = new FormFile(new AsyncOnlyReadStream(zip), 0, zip.Length, "file", "a.zip");

        var started = await CreateController(bus).Start(Household, file, CancellationToken.None);

        await Assert.That(started.Result).IsTypeOf<AcceptedAtRouteResult>();
    }

    [Test]
    public async Task A_running_restore_shows_how_far_it_has_come_and_has_no_summary()
    {
        var detail = await GetRestoreJsonAsync(
            CreateArchiveRestore(ArchiveRestoreStatus.Running, total: 10, done: 4)
        );

        await Assert
            .That(detail.GetRawText())
            .IsEqualTo(
                $$$"""{"id":"{{{RestoreId}}}","state":"Running","startedAt":"2026-12-09T12:00:00+00:00","recipesTotal":10,"recipesDone":4,"fileName":"kung-food.zip"}"""
            );
    }

    [Test]
    public async Task A_done_restore_carries_its_summary_with_each_unreadable_file_and_why()
    {
        var detail = await GetRestoreJsonAsync(
            CreateArchiveRestore(
                ArchiveRestoreStatus.Done,
                summary: new ArchiveRestoreSummary(
                    2,
                    1,
                    1,
                    [new ArchiveUnreadable("recipes/broken-0001.jsonld", "It is not JSON.")],
                    ["Weeknights"],
                    ["Holidays"]
                ),
                total: 4,
                done: 4
            )
        );

        await Assert
            .That(detail.GetRawText())
            .IsEqualTo(
                $$$"""{"id":"{{{RestoreId}}}","state":"Done","startedAt":"2026-12-09T12:00:00+00:00","recipesTotal":4,"recipesDone":4,"fileName":"kung-food.zip","finishedAt":"2026-12-09T12:01:00+00:00","summary":{"added":2,"alreadyHere":1,"photosAdded":1,"unreadable":[{"file":"recipes/broken-0001.jsonld","reason":"It is not JSON."}],"cookbooksMade":["Weeknights"],"cookbooksFilled":["Holidays"]}}"""
            );
    }

    [Test]
    public async Task A_failed_restore_carries_a_code_to_branch_on_and_a_sentence()
    {
        var detail = await GetRestoreJsonAsync(
            CreateArchiveRestore(ArchiveRestoreStatus.Failed, failure: ArchiveProblem.TooCompressed)
        );

        await Assert
            .That(detail.GetRawText())
            .IsEqualTo(
                $$$"""{"id":"{{{RestoreId}}}","state":"Failed","startedAt":"2026-12-09T12:00:00+00:00","recipesTotal":0,"recipesDone":0,"fileName":"kung-food.zip","finishedAt":"2026-12-09T12:01:00+00:00","failure":{"code":"TooCompressed","message":"A file in that zip unpacks to far more than its size in the zip, so the archive was refused."}}"""
            );
    }

    [Test]
    public async Task A_restore_the_handler_does_not_find_is_a_404_no_such_archive_restore()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<GetArchiveRestore>()
            .RespondWith(Result.Fail<ArchiveRestore>(new NoSuchArchiveRestore()));

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/{RestoreId}");

        await AssertProblem(response, 404, "no-such-archive-restore");
    }

    [Test]
    public async Task The_list_is_a_200_of_the_restores_in_the_order_the_handler_gave_them()
    {
        using var site = CreateSite();
        var older = CreateArchiveRestore(ArchiveRestoreStatus.Done) with { Id = Guid.NewGuid() };
        site.Bus.WhenInvokedMessageOf<ListArchiveRestores>(q => q.Caller.HouseholdId == Household)
            .RespondWith<IReadOnlyList<ArchiveRestore>>([CreateArchiveRestore(), older]);

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var listed = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .Select(r => (r.GetProperty("id").GetGuid(), r.GetProperty("state").GetString()!))
            .ToList();
        await Assert.That(listed).IsEquivalentTo([(RestoreId, "Queued"), (older.Id, "Done")]);
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_archive_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = CreateSite();

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_archive_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_only_who_the_caller_is(
        string endpoint
    )
    {
        using var site = CreateSite();

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await AssertProblem(response, 404, "no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
        await Assert.That(((Envelope)site.Bus.Invoked.Single()).Message).IsTypeOf<ResolveCaller>();
    }

    public static IEnumerable<string> ListEndpoints() =>
        ["StartArchiveRestore", "ListArchiveRestores", "GetArchiveRestore"];

    private static HttpRequestMessage BuildRequest(string endpoint) =>
        endpoint switch
        {
            "StartArchiveRestore" => new HttpRequestMessage(HttpMethod.Post, Root)
            {
                Content = BuildUploadContent([1, 2, 3]),
            },
            "ListArchiveRestores" => new HttpRequestMessage(HttpMethod.Get, Root),
            "GetArchiveRestore" => new HttpRequestMessage(HttpMethod.Get, $"{Root}/{RestoreId}"),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };

    private static LiveArchiveRestoresController CreateController(TestMessageContext bus)
    {
        var http = new DefaultHttpContext();
        http.Features.Set(new CallerFeature(new Caller(Sam, Household)));
        return new LiveArchiveRestoresController(bus)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static ResourceExecutingContext CreateFilterContext(long contentLength)
    {
        var http = new DefaultHttpContext();
        http.Request.ContentLength = contentLength;
        return new ResourceExecutingContext(
            new ActionContext(http, new RouteData(), new ActionDescriptor()),
            [],
            []
        );
    }

    private static async Task<JsonElement> AssertProblem(
        HttpResponseMessage response,
        int status,
        string slug
    )
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        await Assert.That(problem.GetProperty("status").GetInt32()).IsEqualTo(status);
        return problem;
    }
}
