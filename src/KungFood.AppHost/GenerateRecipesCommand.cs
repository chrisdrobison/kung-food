using Microsoft.Extensions.DependencyInjection;

/// <summary>Adds the command that asks how large a household to generate, then runs sample data for it.</summary>
internal static class GenerateRecipesCommand
{
    public const string Name = "generate-recipes";
    public const string Recipes = "recipes";
    public const string Cookbooks = "cookbooks";
    public const string PhotoPercent = "photo-percent";

    public static IResourceBuilder<T> WithGenerateRecipesCommand<T>(
        this IResourceBuilder<T> sampleData
    )
        where T : IResourceWithEnvironment
    {
        InteractionInputCollection? answers = null;

        return sampleData
            .WithEnvironment(context =>
            {
                if (answers is null)
                    return;
                context.EnvironmentVariables["SAMPLE_RECIPES"] = answers.GetString(Recipes)!;
                context.EnvironmentVariables["SAMPLE_COOKBOOKS"] = answers.GetString(Cookbooks)!;
                context.EnvironmentVariables["SAMPLE_PHOTO_PERCENT"] = answers.GetString(
                    PhotoPercent
                )!;
            })
            .WithCommand(
                Name,
                "Generate recipes",
                async context =>
                {
                    answers = context.Arguments;
                    try
                    {
                        return await context
                            .Services.GetRequiredService<ResourceCommandService>()
                            .ExecuteCommandAsync(
                                sampleData.Resource,
                                KnownResourceCommands.StartCommand,
                                context.CancellationToken
                            );
                    }
                    finally
                    {
                        answers = null;
                    }
                },
                new CommandOptions
                {
                    Description = "Fill a separate household with as many recipes as you ask for.",
                    IconName = "BookAdd",
                    IsHighlighted = true,
                    Arguments =
                    [
                        CreateNumber(Recipes, "Recipes", "1000", "The total wanted, 10 to 5000."),
                        CreateNumber(Cookbooks, "Cookbooks", "20", "0 to 100."),
                        CreateNumber(
                            PhotoPercent,
                            "Recipes with a photo (%)",
                            "80",
                            "0 to 100. Photos take the longest."
                        ),
                    ],
                    ValidateArguments = context =>
                    {
                        CheckRange(context, Recipes, 10, 5000);
                        CheckRange(context, Cookbooks, 0, 100);
                        CheckRange(context, PhotoPercent, 0, 100);
                        return Task.CompletedTask;
                    },
                    UpdateState = context =>
                        context.ResourceSnapshot.State?.Text is { } state
                        && (
                            state == KnownResourceStates.NotStarted
                            || KnownResourceStates.TerminalStates.Contains(state)
                        )
                            ? ResourceCommandState.Enabled
                            : ResourceCommandState.Disabled,
                }
            );
    }

    private static InteractionInput CreateNumber(
        string name,
        string label,
        string value,
        string description
    ) =>
        new()
        {
            Name = name,
            Label = label,
            Description = description,
            InputType = InputType.Number,
            Required = true,
            Value = value,
        };

    private static void CheckRange(
        InputsDialogValidationContext context,
        string name,
        int least,
        int most
    )
    {
        if (
            !int.TryParse(context.Inputs.GetString(name), out var number)
            || number < least
            || number > most
        )
            context.AddValidationError(name, $"Enter a whole number from {least} to {most}.");
    }
}
