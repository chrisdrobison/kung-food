using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportPageInvalid() : Error("the page sent from the browser is empty");
