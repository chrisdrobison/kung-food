namespace KungFood.SampleData.Generating;

/// <summary>How large the generated household must be.</summary>
public sealed record GenerationRequest(int Recipes, int Cookbooks, int PhotoPercent)
{
    /// <summary>Reads the request from the environment; null when none asks for a generated household.</summary>
    public static GenerationRequest? ReadEnvironment() =>
        string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SAMPLE_RECIPES"))
            ? null
            : new GenerationRequest(
                ReadNumber("SAMPLE_RECIPES", 10, 5000),
                ReadNumber("SAMPLE_COOKBOOKS", 0, 100),
                ReadNumber("SAMPLE_PHOTO_PERCENT", 0, 100)
            );

    private static int ReadNumber(string name, int least, int most) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out var number)
        && number >= least
        && number <= most
            ? number
            : throw new SampleDataException($"{name} must be a number from {least} to {most}.");
}
