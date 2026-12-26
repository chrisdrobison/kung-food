using FluentResults;
using KungFood.Application.Models;
using KungFood.Domain.Models;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web;

/// <summary>Turns what a model call refused with into the problem an endpoint answers, or null for any other error.</summary>
internal static class ModelRefusals
{
    public static ProblemDetails? ToProblem(IError error) =>
        error switch
        {
            ModelBudgetSpent spent => Problems.ModelBudgetSpent.CreateProblemDetails(
                $"This household has used ${spent.SpentUsd} of its ${spent.CapUsd} model budget for the month. It starts again next month."
            ),
            ModelCeilingReached => Problems.ModelCeilingReached.CreateProblemDetails(
                "Every household together has used this server's model ceiling for the month. AI starts again on the 1st."
            ),
            ModelUnavailable => Problems.ModelUnavailable.CreateProblemDetails(
                "No model is available right now. Everything that does not need one still works."
            ),
            ModelAnswerNotUsable => Problems.ModelAnswerNotUsable.CreateProblemDetails(
                "The model answered, but not in the form that was asked for, so nothing was kept."
            ),
            HouseholdModelKeyNotUsable unusable => ToProblem(unusable.Fault),
            _ => null,
        };

    private static ProblemDetails ToProblem(HouseholdModelKeyFault fault)
    {
        var (reason, detail) = fault switch
        {
            HouseholdModelKeyFault.NeedsSavingAgain => (
                "needs-saving-again",
                "This household's own AI key can no longer be opened. An owner has to save it again."
            ),
            HouseholdModelKeyFault.Refused => (
                "refused",
                "This household's AI provider refused the call. An owner can check the key or save a new one."
            ),
            HouseholdModelKeyFault.OutOfCredit => (
                "out-of-credit",
                "This household's account with its AI provider is out of credit or at a spending limit."
            ),
            HouseholdModelKeyFault.NotFound => (
                "not-found",
                "This household's AI provider could not use the model or the address saved with its key."
            ),
            HouseholdModelKeyFault.AddressNotPublic => (
                "address-not-public",
                "The address of this household's AI service is not a public one, so it was not called."
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(fault)),
        };
        var problem = Problems.HouseholdModelKeyNotUsable.CreateProblemDetails(detail);
        problem.Extensions["reason"] = reason;
        return problem;
    }
}
