using System.Diagnostics;

namespace KungFood.PlannerModelEvaluation;

public static class WishRunner
{
    public static async Task<List<WishResult>> RunAsync(
        GatewayHost gateway,
        IReadOnlyList<WishCase> cases
    )
    {
        List<WishResult> results = [];
        foreach (var (c, i) in cases.Select((c, i) => (c, i)))
        {
            gateway.DryRun?.Prepare(CannedAnswers.Wish(i, c));
            var clock = Stopwatch.StartNew();
            var outcome = await gateway.Gateway.AskAsync<WeekWishes>(
                EvaluationCapability.Value,
                WishInstructions.Text,
                WishInput.For(c)
            );
            clock.Stop();
            var call = CallRecord.Of(outcome, clock.ElapsedMilliseconds);
            var answer = outcome.IsAnswered ? outcome.Answer.Value : null;
            results.Add(new WishResult(c, call, WishScorer.Score(c, answer), answer));
            Console.WriteLine(
                $"wishes {i + 1}/{cases.Count} {c.Id} {call.Outcome} {call.LatencyMs} ms"
            );
        }
        return results;
    }
}
