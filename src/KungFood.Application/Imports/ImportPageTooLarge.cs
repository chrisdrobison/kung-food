using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportPageTooLarge()
    : Error("the page sent from the browser is larger than the limit");
