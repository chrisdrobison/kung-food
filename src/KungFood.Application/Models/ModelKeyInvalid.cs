using FluentResults;
using KungFood.Domain.Models;

namespace KungFood.Application.Models;

public sealed class ModelKeyInvalid(ModelKeyField field, ModelKeyProblemReason reason)
    : Error($"the model key's {field} is {reason}")
{
    public ModelKeyField Field { get; } = field;

    public ModelKeyProblemReason Reason { get; } = reason;
}
