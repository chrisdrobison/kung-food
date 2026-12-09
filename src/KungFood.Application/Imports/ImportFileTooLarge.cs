using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportFileTooLarge() : Error("the uploaded file is larger than the limit");
