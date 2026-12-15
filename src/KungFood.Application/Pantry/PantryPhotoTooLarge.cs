using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryPhotoTooLarge() : Error("a photo is larger than 20 MB");
