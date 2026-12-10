using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class CookbookNameTaken() : Error("another cookbook of the household has that name");
