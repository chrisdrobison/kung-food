using KungFood.Domain.Models;

namespace KungFood.PlannerModelEvaluation;

/// <summary>Both calls are routed as an existing capability, so no product code changes; the tool's configuration gives that capability its model.</summary>
public static class EvaluationCapability
{
    public const ModelCapability Value = ModelCapability.ExtractRecipe;
}
