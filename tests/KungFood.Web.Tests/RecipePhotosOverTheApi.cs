using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Application.Storage;
using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Web.Tests;

/// <summary>
/// The photo endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What a photo does is
/// tested on Postgres, in KungFood.Integration.Tests/RecipePhotos.
/// </summary>
public class RecipePhotosOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Root = $"/api/households/{Household}/recipes/{RecipeId}";
    private static readonly string PhotoPath = $"{Root}/photo";

    private static EdgeOnlySite CreateSite()
    {
        var site = new EdgeOnlySite();
        site.AddMember(Sam, Household);
        return site;
    }

    private static RecipePhoto CreatePhoto(
        RecipePhotoState state = RecipePhotoState.Processing,
        RecipePhotoFailure? failure = null,
        string? placeholder = null,
        IReadOnlyList<PhotoVariant>? variants = null
    ) =>
        new(
            Guid.Parse("11111111-2222-3333-4444-555555555555"),
            RecipeId,
            new BlobId(Guid.NewGuid()),
            ImageFormat.Heic,
            1536,
            2040,
            state,
            Sam,
            Day,
            placeholder,
            variants,
            failure
        );

    private static PhotoVariant CreatePhotoVariant(
        int edge,
        int width,
        int height,
        PhotoVariantFormat format
    ) => new(edge, width, height, format, new BlobId(Guid.NewGuid()), 1000);

    private static MultipartFormDataContent BuildUploadContent(
        byte[] bytes,
        string name = "photo.jpg"
    )
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return new MultipartFormDataContent { { file, "file", name } };
    }

    /// <summary>Answers every AddRecipePhoto as given and keeps the commands it got.</summary>
    private static List<AddRecipePhoto> CaptureAddRecipePhotoCommands(
        EdgeOnlySite site,
        Result<RecipePhoto> answer
    )
    {
        var got = new List<AddRecipePhoto>();
        site.Bus.WhenInvokedMessageOf<AddRecipePhoto>(c =>
            {
                got.Add(c);
                return true;
            })
            .RespondWith(answer);
        return got;
    }

    [Test]
    public async Task A_photo_is_a_202_at_the_recipe_with_the_photo_processing_and_the_file_reaching_the_command()
    {
        using var site = CreateSite();
        var bytes = new byte[] { 1, 2, 3, 4 };
        site.Bus.WhenInvokedMessageOf<AddRecipePhoto>(c =>
                c.Caller.HouseholdId == Household
                && c.Caller.AccountId == Sam
                && c.RecipeId == RecipeId
                && c.Content.SequenceEqual(bytes)
            )
            .RespondWith(Result.Ok(CreatePhoto()));

        var response = await site.CreateClient(Sam)
            .PutAsync(PhotoPath, BuildUploadContent(bytes, "IMG_0001.HEIC"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(response.Headers.Location!.AbsolutePath).IsEqualTo(Root);
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(detail.GetRawText())
            .IsEqualTo(
                """{"state":"Processing","width":1536,"height":2040,"placeholder":null,"version":"11111111222233334444555555555555","variants":[],"failureReason":null}"""
            );
    }

    [Test]
    [Arguments("640.avif", "image/avif")]
    [Arguments("320.webp", "image/webp")]
    public async Task A_ready_photo_is_streamed_with_its_type_a_year_of_private_caching_and_no_sniffing(
        string variant,
        string contentType
    )
    {
        using var site = CreateSite();
        var bytes = new byte[] { 9, 8, 7, 6, 5 };
        site.Bus.WhenInvokedMessageOf<GetRecipePhotoImage>(q =>
                q.Caller.HouseholdId == Household && q.RecipeId == RecipeId && q.Variant == variant
            )
            .RespondWith(Result.Ok(new Blob(bytes, contentType)));

        var response = await site.CreateClient(Sam).GetAsync($"{PhotoPath}/{variant}?v=abc");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo(contentType);
        await Assert
            .That(await response.Content.ReadAsByteArrayAsync())
            .IsEquivalentTo(bytes, CollectionOrdering.Matching);
        var cache = response.Headers.CacheControl!;
        await Assert.That(cache.Private).IsTrue();
        await Assert.That(cache.MaxAge).IsEqualTo(TimeSpan.FromDays(365));
        await Assert.That(cache.Extensions.Any(e => e.Name == "immutable")).IsTrue();
        await Assert
            .That(response.Headers.GetValues("X-Content-Type-Options").Single())
            .IsEqualTo("nosniff");
    }

    [Test]
    public async Task Removing_a_photo_is_a_204()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<RemoveRecipePhoto>(c =>
                c.Caller.HouseholdId == Household && c.RecipeId == RecipeId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync(PhotoPath);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    [Arguments("PutRecipePhoto", "no-such-recipe", 404)]
    [Arguments("DeleteRecipePhoto", "no-such-recipe", 404)]
    [Arguments("DeleteRecipePhoto", "no-such-recipe-photo", 404)]
    [Arguments("GetRecipePhotoImage", "no-such-recipe", 404)]
    [Arguments("GetRecipePhotoImage", "no-such-recipe-photo", 404)]
    public async Task A_refusal_of_a_handler_is_its_problem(
        string endpoint,
        string slug,
        int status
    )
    {
        using var site = CreateSite();
        IError refusal = slug == "no-such-recipe" ? new NoSuchRecipe() : new NoSuchRecipePhoto();
        switch (endpoint)
        {
            case "PutRecipePhoto":
                site.Bus.WhenInvokedMessageOf<AddRecipePhoto>()
                    .RespondWith(Result.Fail<RecipePhoto>(refusal));
                break;
            case "DeleteRecipePhoto":
                site.Bus.WhenInvokedMessageOf<RemoveRecipePhoto>()
                    .RespondWith(Result.Fail(refusal));
                break;
            default:
                site.Bus.WhenInvokedMessageOf<GetRecipePhotoImage>()
                    .RespondWith(Result.Fail<Blob>(refusal));
                break;
        }

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await AssertProblem(response, status, slug);
    }

    [Test]
    [Arguments(
        RecipePhotoReason.Empty,
        "Send a photo in the part named file; it was missing or empty."
    )]
    [Arguments(
        RecipePhotoReason.Unsupported,
        "That picture cannot be used. Send a JPEG, PNG, WebP or HEIC photo."
    )]
    [Arguments(
        RecipePhotoReason.NotAnImage,
        "That file is not a photo. Send a JPEG, PNG, WebP or HEIC photo."
    )]
    public async Task A_file_that_cannot_be_a_photo_is_a_400_recipe_photo_invalid_that_says_why(
        RecipePhotoReason reason,
        string detail
    )
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<AddRecipePhoto>()
            .RespondWith(Result.Fail<RecipePhoto>(new RecipePhotoInvalid(reason)));

        var response = await site.CreateClient(Sam)
            .PutAsync(PhotoPath, BuildUploadContent([1, 2, 3]));

        var problem = await AssertProblem(response, 400, "recipe-photo-invalid");
        await Assert.That(problem.GetProperty("detail").GetString()).IsEqualTo(detail);
    }

    [Test]
    public async Task A_photo_too_large_for_the_handler_is_a_413_recipe_photo_too_large()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<AddRecipePhoto>()
            .RespondWith(Result.Fail<RecipePhoto>(new RecipePhotoTooLarge()));

        var response = await site.CreateClient(Sam)
            .PutAsync(PhotoPath, BuildUploadContent([1, 2, 3]));

        await AssertProblem(response, 413, "recipe-photo-too-large");
    }

    [Test]
    public async Task A_household_at_its_storage_quota_is_a_409_storage_quota_reached()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<AddRecipePhoto>()
            .RespondWith(Result.Fail<RecipePhoto>(new StorageQuotaReached()));

        var response = await site.CreateClient(Sam)
            .PutAsync(PhotoPath, BuildUploadContent([1, 2, 3]));

        var problem = await AssertProblem(response, 409, "storage-quota-reached");
        await Assert
            .That(problem.GetProperty("title").GetString())
            .IsEqualTo("Not enough storage left");
    }

    [Test]
    public async Task A_missing_part_and_an_empty_part_reach_the_command_as_no_content()
    {
        using var site = CreateSite();
        var got = CaptureAddRecipePhotoCommands(
            site,
            Result.Fail<RecipePhoto>(new RecipePhotoInvalid(RecipePhotoReason.Empty))
        );

        await site.CreateClient(Sam)
            .PutAsync(
                PhotoPath,
                new MultipartFormDataContent { { new StringContent("x"), "other" } }
            );
        await site.CreateClient(Sam).PutAsync(PhotoPath, BuildUploadContent([]));

        await Assert
            .That(got.Select(c => c.Content.Length))
            .IsEquivalentTo([0, 0], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_file_over_fifteen_megabytes_reaches_the_command_as_a_file_one_byte_over_the_limit()
    {
        using var site = CreateSite();
        var got = CaptureAddRecipePhotoCommands(
            site,
            Result.Fail<RecipePhoto>(new RecipePhotoTooLarge())
        );

        await site.CreateClient(Sam)
            .PutAsync(PhotoPath, BuildUploadContent(new byte[RecipePhotoRules.MaxBytes + 1]));

        await Assert.That(got.Single().Content.LongLength).IsEqualTo(RecipePhotoRules.MaxBytes + 1);
    }

    [Test]
    public async Task A_request_declaring_a_body_over_the_limit_is_a_413_before_it_is_read()
    {
        using var site = CreateSite();

        var got = CaptureAddRecipePhotoCommands(site, Result.Ok(CreatePhoto()));

        var response = await site.CreateClient(Sam)
            .PutAsync(
                PhotoPath,
                BuildUploadContent(new byte[RecipePhotoRules.MaxBytes + 128 * 1024])
            );
        await AssertProblem(response, 413, "recipe-photo-too-large");
        await Assert.That(got).IsEmpty();
    }

    [Test]
    public async Task A_recipe_with_a_ready_photo_carries_it_on_the_wire_and_one_without_has_no_photo_member()
    {
        using var site = CreateSite();
        var ready = CreatePhoto(
            RecipePhotoState.Ready,
            placeholder: "LEHV6nWB2yk8pyo0adR*.7kCMdnj",
            variants:
            [
                CreatePhotoVariant(1920, 1440, 1920, PhotoVariantFormat.WebP),
                CreatePhotoVariant(320, 240, 320, PhotoVariantFormat.Avif),
                CreatePhotoVariant(320, 240, 320, PhotoVariantFormat.WebP),
                CreatePhotoVariant(1920, 1440, 1920, PhotoVariantFormat.Avif),
            ]
        );
        var bare = new Recipe(RecipeId, "Toast", [], [], Day, Day, 1);
        site.Bus.WhenInvokedMessageOf<GetRecipe>()
            .RespondWith(Result.Ok(bare with { Photo = ready }));
        site.Bus.WhenInvokedMessageOf<ListRecipes>()
            .RespondWith(
                Result.Ok<IReadOnlyList<RecipeListing>>([
                    new RecipeListing(RecipeId, "Toast", Day, ready),
                    new RecipeListing(Guid.NewGuid(), "Soup", Day),
                ])
            );

        var one = await site.CreateClient(Sam).GetAsync(Root);
        var many = await site.CreateClient(Sam).GetAsync($"/api/households/{Household}/recipes");

        var detail = (await one.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("photo");
        await Assert
            .That(detail.GetRawText())
            .IsEqualTo(
                """{"state":"Ready","width":1536,"height":2040,"placeholder":"LEHV6nWB2yk8pyo0adR*.7kCMdnj","version":"11111111222233334444555555555555","variants":[{"edge":320,"width":240,"height":320},{"edge":1920,"width":1440,"height":1920}],"failureReason":null}"""
            );
        var listed = (await many.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(listed[0].GetProperty("photo").GetRawText())
            .IsEqualTo(detail.GetRawText());
        await Assert.That(listed[1].TryGetProperty("photo", out _)).IsFalse();
    }

    [Test]
    [Arguments(
        RecipePhotoFailure.Damaged,
        "The photo is damaged and could not be read. Try another photo."
    )]
    [Arguments(
        RecipePhotoFailure.Unsupported,
        "The photo uses a feature that cannot be read. Try another photo."
    )]
    [Arguments(
        RecipePhotoFailure.TooLarge,
        "The photo has too many pixels to prepare. Try a smaller photo."
    )]
    [Arguments(
        RecipePhotoFailure.Unavailable,
        "The photo could not be prepared just now. Try again, or try another photo."
    )]
    public async Task A_failed_photo_says_why_in_a_sentence_and_has_no_variants(
        RecipePhotoFailure failure,
        string sentence
    )
    {
        using var site = CreateSite();
        var bare = new Recipe(RecipeId, "Toast", [], [], Day, Day, 1);
        site.Bus.WhenInvokedMessageOf<GetRecipe>()
            .RespondWith(
                Result.Ok(bare with { Photo = CreatePhoto(RecipePhotoState.Failed, failure) })
            );

        var response = await site.CreateClient(Sam).GetAsync(Root);
        var photo = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("photo");
        await Assert.That(photo.GetProperty("state").GetString()).IsEqualTo("Failed");
        await Assert.That(photo.GetProperty("failureReason").GetString()).IsEqualTo(sentence);
        await Assert.That(photo.GetProperty("variants").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_photo_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = CreateSite();

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_photo_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_only_who_the_caller_is(
        string endpoint
    )
    {
        using var site = CreateSite();

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));
        await AssertProblem(response, 404, "no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
        await Assert
            .That(((Wolverine.Envelope)site.Bus.Invoked.Single()).Message)
            .IsTypeOf<ResolveCaller>();
    }

    public static IEnumerable<string> ListEndpoints() =>
        ["PutRecipePhoto", "DeleteRecipePhoto", "GetRecipePhotoImage"];

    private static HttpRequestMessage BuildRequest(string endpoint) =>
        endpoint switch
        {
            "PutRecipePhoto" => new HttpRequestMessage(HttpMethod.Put, PhotoPath)
            {
                Content = BuildUploadContent([1, 2, 3]),
            },
            "DeleteRecipePhoto" => new HttpRequestMessage(HttpMethod.Delete, PhotoPath),
            "GetRecipePhotoImage" => new HttpRequestMessage(
                HttpMethod.Get,
                $"{PhotoPath}/640.avif"
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };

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
