using FluentResults;

namespace KungFood.Application.CookLog;

public sealed class NoSuchCookLogEntry()
    : Error("the recipe has no cook log entry with that id in the household");
