namespace KungFood.Integration.Tests.UseCases;

/// <summary>A use-case system of its own for an instance that switched Open Food Facts off (<c>OpenFoodFacts:Enabled</c> false). Only the test of that switch uses it.</summary>
public sealed class UseCaseSystemWithoutOpenFoodFacts()
    : UseCaseSystem(new AmbientClock(), "usecases_no_off", openFoodFactsOn: false);
