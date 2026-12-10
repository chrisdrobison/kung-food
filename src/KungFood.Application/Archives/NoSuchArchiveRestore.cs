using FluentResults;

namespace KungFood.Application.Archives;

public sealed class NoSuchArchiveRestore()
    : Error("no archive with that id is being brought into the household");
