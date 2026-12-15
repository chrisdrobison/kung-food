using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryPhotosInvalid()
    : Error("give 1 to 3 photos, each a JPEG, PNG or HEIC picture that can be read");
