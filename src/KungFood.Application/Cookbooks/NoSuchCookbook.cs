using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class NoSuchCookbook() : Error("no cookbook with that id is in the household");
