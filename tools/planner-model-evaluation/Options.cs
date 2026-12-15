namespace KungFood.PlannerModelEvaluation;

public sealed record Options(string ModelConfig, string? Only, int? Limit, string Out, bool DryRun)
{
    public const string Usage =
        "dotnet run --project tools/planner-model-evaluation -- --model-config <name> [--only wishes|explanations] [--limit N] [--out <folder>] [--dry-run]";

    public static Options? Parse(string[] args, out string? error)
    {
        error = null;
        string? config = null,
            only = null,
            output = null;
        int? limit = null;
        var dry = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--dry-run":
                    dry = true;
                    break;
                case "--model-config" when i + 1 < args.Length:
                    config = args[++i];
                    break;
                case "--only" when i + 1 < args.Length:
                    only = args[++i];
                    break;
                case "--limit"
                    when i + 1 < args.Length && int.TryParse(args[i + 1], out var n) && n > 0:
                    limit = n;
                    i++;
                    break;
                case "--out" when i + 1 < args.Length:
                    output = args[++i];
                    break;
                default:
                    error = $"Unknown or incomplete argument: {args[i]}";
                    return null;
            }
        }

        if (only is not (null or "wishes" or "explanations"))
        {
            error = "--only is wishes or explanations";
            return null;
        }
        if (config is null && !dry)
        {
            error = "--model-config is required unless --dry-run";
            return null;
        }
        return new Options(
            config ?? "default",
            only,
            limit,
            output
                ?? Path.Combine(
                    "planner-evaluation",
                    $"{DateTime.UtcNow:yyyyMMdd-HHmmss}{(dry ? "-dry" : "")}"
                ),
            dry
        );
    }
}
