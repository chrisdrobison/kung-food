namespace KungFood.Domain.Models;

/// <summary>Why a household's model key cannot be kept. It never carries the value.</summary>
public sealed record ModelKeyProblem(ModelKeyField Field, ModelKeyProblemReason Reason);
