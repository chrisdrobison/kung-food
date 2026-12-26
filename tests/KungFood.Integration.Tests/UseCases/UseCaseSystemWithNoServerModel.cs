namespace KungFood.Integration.Tests.UseCases;

/// <summary>A use-case system of its own for a server with no model provider. Only the test of a household's key on one uses it.</summary>
public sealed class UseCaseSystemWithNoServerModel : UseCaseSystem
{
    public UseCaseSystemWithNoServerModel()
        : base(new AmbientClock(), "usecases_no_model") => Models.IsConfigured = false;
}
