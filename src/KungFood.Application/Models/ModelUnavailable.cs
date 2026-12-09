using FluentResults;

namespace KungFood.Application.Models;

public sealed class ModelUnavailable(string reason) : Error($"the model is unavailable: {reason}");
