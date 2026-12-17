using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class CookbookOrderMismatch()
    : Error("the order does not hold exactly the cookbook's recipes and sections, each once");
