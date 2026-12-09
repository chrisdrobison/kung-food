using FluentResults;

namespace KungFood.Application.Models;

public sealed class ModelAnswerNotUsable(string reason)
    : Error($"the model's answer did not fit the schema asked for: {reason}");
