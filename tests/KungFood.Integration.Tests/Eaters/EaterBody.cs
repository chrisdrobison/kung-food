namespace KungFood.Integration.Tests.Eaters;

internal sealed record EaterBody(
    Guid Id,
    string Name,
    bool HasLogin,
    List<string> DietaryFlags,
    List<EaterFoodBody>? Foods = null
);
