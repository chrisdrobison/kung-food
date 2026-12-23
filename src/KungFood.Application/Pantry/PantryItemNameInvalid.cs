using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryItemNameInvalid()
    : Error("the request does not name one food or one valid name");
