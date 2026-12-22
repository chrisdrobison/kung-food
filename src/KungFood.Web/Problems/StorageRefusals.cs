using FluentResults;
using KungFood.Application.Storage;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web;

/// <summary>Turns what a store of a file refused with into the problem an endpoint answers, or null for any other error.</summary>
internal static class StorageRefusals
{
    public static ProblemDetails? ToProblem(IError error) =>
        error switch
        {
            StorageQuotaReached => Problems.StorageQuotaReached.CreateProblemDetails(
                "The household is at its storage quota, or the archive to restore is larger than what is left of it. Nothing was stored. An instance admin can raise the quota; removing photos frees space at once."
            ),
            _ => null,
        };
}
