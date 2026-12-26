using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Application.Models;
using KungFood.Contracts;
using KungFood.Domain.Models;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A household's own key for a model provider: an owner saves, reads about and removes it. The key is never given back.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/model-key")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class HouseholdModelKeyController(IMessageBus bus) : ControllerBase
{
    /// <summary>Says what is kept of the household's model key. Only an owner may.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">What is kept, or a null `key` when there is none. It never holds the key.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "GetHouseholdModelKey")]
    [ProducesResponseType<HouseholdModelKeyStatus>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdModelKeyStatus>> Get(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<SavedHouseholdModelKey?>>(
            new GetHouseholdModelKey(HttpContext.GetCaller()),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToStatus()) : ToRefusal(read);
    }

    /// <summary>Saves a model key for the household in place of any it had. Only an owner may.</summary>
    /// <remarks>The key is sealed before it is kept and is never given back.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The provider and the parts it takes.</param>
    /// <response code="200">What is now kept.</response>
    /// <response code="400">A part of the key cannot be kept (`model-key-invalid`), the body is not understood, or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpPut(Name = "SaveHouseholdModelKey")]
    [ProducesResponseType<HouseholdModelKeyStatus>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdModelKeyStatus>> Save(
        Guid householdId,
        HouseholdModelKeySave request,
        CancellationToken cancellationToken
    )
    {
        // The request reader also takes a number, which may name no provider.
        if (!Enum.IsDefined(request.Provider))
        {
            ModelState.AddModelError("provider", "There is no such provider.");
            return ValidationProblem(ModelState);
        }

        var saved = await bus.InvokeAsync<Result<SavedHouseholdModelKey>>(
            new SaveHouseholdModelKey(
                HttpContext.GetCaller(),
                request.Provider.ToDomain(),
                request.Key is null ? null : new ModelKeySecret(request.Key),
                request.Region,
                request.Address,
                request.Model
            ),
            cancellationToken
        );
        return saved.IsSuccess ? Ok(saved.Value.ToStatus()) : ToRefusal(saved);
    }

    /// <summary>Removes the household's model key. Only an owner may.</summary>
    /// <remarks>Removing when there is none is not an error.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="204">The household keeps no model key.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpDelete(Name = "RemoveHouseholdModelKey")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Remove(Guid householdId, CancellationToken cancellationToken)
    {
        var removed = await bus.InvokeAsync<Result>(
            new RemoveHouseholdModelKey(HttpContext.GetCaller()),
            cancellationToken
        );
        return removed.IsSuccess ? NoContent() : ToRefusal(removed);
    }

    private ActionResult ToRefusal(ResultBase result)
    {
        switch (result.Errors[0])
        {
            case NoSuchHousehold:
                return StatusCode(
                    Problems.NoSuchHousehold.Status,
                    Problems.NoSuchHousehold.CreateProblemDetails(Problems.NoSuchHouseholdDetail)
                );
            case NotAnOwner:
                return StatusCode(
                    Problems.OwnerOnly.Status,
                    Problems.OwnerOnly.CreateProblemDetails(
                        "Only an owner of the household may see or change its model key."
                    )
                );
            case ModelKeyInvalid invalid:
                var problem = Problems.ModelKeyInvalid.CreateProblemDetails(
                    DescribeModelKeyProblem(invalid)
                );
                problem.Extensions["field"] = GetFieldCode(invalid.Field);
                problem.Extensions["reason"] = GetReasonCode(invalid.Reason);
                return StatusCode(Problems.ModelKeyInvalid.Status, problem);
            default:
                return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    private static string DescribeModelKeyProblem(ModelKeyInvalid invalid) =>
        (invalid.Field, invalid.Reason) switch
        {
            (ModelKeyField.Key, ModelKeyProblemReason.Missing) => "This provider needs a key.",
            (ModelKeyField.Key, ModelKeyProblemReason.TooLong) =>
                "A key is at most 4,096 characters.",
            (ModelKeyField.Key, ModelKeyProblemReason.Malformed) =>
                "A key is plain ASCII letters, digits and punctuation, with no spaces.",
            (ModelKeyField.Region, ModelKeyProblemReason.Missing) => "Bedrock needs a region.",
            (ModelKeyField.Region, ModelKeyProblemReason.NotUsed) => "Only Bedrock takes a region.",
            (ModelKeyField.Region, ModelKeyProblemReason.Malformed) =>
                "A region is an AWS region name, such as us-east-1.",
            (ModelKeyField.Region, ModelKeyProblemReason.TooLong) =>
                "A region is at most 32 characters.",
            (ModelKeyField.Address, ModelKeyProblemReason.Missing) =>
                "An OpenAI-compatible service needs an address.",
            (ModelKeyField.Address, ModelKeyProblemReason.NotUsed) =>
                "Only an OpenAI-compatible service takes an address.",
            (ModelKeyField.Address, ModelKeyProblemReason.TooLong) =>
                "An address is at most 500 characters.",
            (ModelKeyField.Address, ModelKeyProblemReason.Malformed) =>
                "An address starts with https:// and is plain ASCII with no spaces, backslash, user name, password, query or fragment.",
            (ModelKeyField.Address, ModelKeyProblemReason.NotPublic) =>
                "That address does not lead to a public web server.",
            (ModelKeyField.Model, ModelKeyProblemReason.Missing) =>
                "This provider needs a model name.",
            (ModelKeyField.Model, ModelKeyProblemReason.NotUsed) =>
                "Only OpenAI and an OpenAI-compatible service take a model name.",
            (ModelKeyField.Model, ModelKeyProblemReason.TooLong) =>
                "A model name is at most 200 characters.",
            (ModelKeyField.Model, ModelKeyProblemReason.Malformed) =>
                "A model name is plain ASCII with no spaces.",
            _ => "That part of the model key cannot be kept.",
        };

    private static string GetFieldCode(ModelKeyField field) =>
        field switch
        {
            ModelKeyField.Key => "key",
            ModelKeyField.Region => "region",
            ModelKeyField.Model => "model",
            _ => "address",
        };

    private static string GetReasonCode(ModelKeyProblemReason reason) =>
        reason switch
        {
            ModelKeyProblemReason.Missing => "missing",
            ModelKeyProblemReason.NotUsed => "not-used",
            ModelKeyProblemReason.TooLong => "too-long",
            ModelKeyProblemReason.NotPublic => "not-public",
            _ => "malformed",
        };
}
