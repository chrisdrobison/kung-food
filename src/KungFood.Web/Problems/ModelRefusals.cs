using FluentResults;
using KungFood.Application.Models;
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
            _ => null,
        };
}
