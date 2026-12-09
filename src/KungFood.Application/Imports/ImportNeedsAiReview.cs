using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportNeedsAiReview()
    : Error("the import has parts a model filled in, and the member has not confirmed them");
