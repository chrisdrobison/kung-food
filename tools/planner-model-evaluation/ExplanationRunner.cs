using System.Diagnostics;

namespace KungFood.PlannerModelEvaluation;

public static class ExplanationRunner
{
    public static async Task<List<ExplanationResult>> RunAsync(
        GatewayHost gateway,
        IReadOnlyList<ExplanationCase> cases
    )
    {
        List<ExplanationResult> results = [];
        foreach (var (c, i) in cases.Select((c, i) => (c, i)))
        {
            gateway.DryRun?.Prepare(CannedAnswers.Explanation(i, c));
            var clock = Stopwatch.StartNew();
            var outcome = await gateway.Gateway.AskAsync<WeekExplanations>(
                EvaluationCapability.Value,
                ExplanationInstructions.Text,
                ExplanationInput.For(c)
            );
            clock.Stop();
            var call = CallRecord.Of(outcome, clock.ElapsedMilliseconds);
            var answer = outcome.IsAnswered ? outcome.Answer.Value : null;
            results.Add(new ExplanationResult(c, call, ExplanationScorer.Score(c, answer), answer));
            Console.WriteLine(
                $"explanations {i + 1}/{cases.Count} {c.Id} {call.Outcome} {call.LatencyMs} ms"
            );
        }
        return results;
    }
}
