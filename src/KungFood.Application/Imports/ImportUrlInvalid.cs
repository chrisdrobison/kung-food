using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportUrlInvalid()
    : Error("the address is missing, too long, or not an http or https address with no user-info");
