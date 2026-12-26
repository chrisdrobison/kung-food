namespace KungFood.Domain.Models;

/// <summary>What is wrong with a part of a household's model key.</summary>
public enum ModelKeyProblemReason
{
    Missing,
    NotUsed,
    TooLong,
    Malformed,
    NotPublic,
}
