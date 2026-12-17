using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class NoSuchCookbookSection() : Error("the cookbook has no section with that id");
