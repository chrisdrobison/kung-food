using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportTextInvalid()
    : Error("the pasted text is empty or longer than the limit");
