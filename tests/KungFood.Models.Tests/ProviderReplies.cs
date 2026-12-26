using System.Text.Json;
using KungFood.Domain.Models;

namespace KungFood.Models.Tests;

/// <summary>A conforming answer in the shape each provider's API gives it.</summary>
internal static class ProviderReplies
{
    public static string Build(HouseholdModelProvider provider, int tokens = 1_000_000) =>
        provider switch
        {
            HouseholdModelProvider.Anthropic =>
                $$$"""{"id":"msg_1","type":"message","role":"assistant","model":"claude-haiku-5-5","content":[{"type":"text","text":{{{JsonSerializer.Serialize(HouseholdGatewayHost.Answer)}}}}],"stop_reason":"end_turn","stop_sequence":null,"usage":{"input_tokens":{{{tokens}}},"output_tokens":{{{tokens}}}}}""",
            // Bedrock answers a typed request as a call of the tool the adapter offers.
            HouseholdModelProvider.Bedrock =>
                $$$"""{"output":{"message":{"role":"assistant","content":[{"toolUse":{"toolUseId":"t1","name":"generate_response","input":{{{HouseholdGatewayHost.Answer}}}}}]}},"stopReason":"tool_use","usage":{"inputTokens":{{{tokens}}},"outputTokens":{{{tokens}}},"totalTokens":2000000},"metrics":{"latencyMs":1}}""",
            _ =>
                $$$"""{"id":"chatcmpl-1","object":"chat.completion","created":1,"model":"m","choices":[{"index":0,"message":{"role":"assistant","content":{{{JsonSerializer.Serialize(HouseholdGatewayHost.Answer)}}}},"finish_reason":"stop"}],"usage":{"prompt_tokens":{{{tokens}}},"completion_tokens":{{{tokens}}},"total_tokens":2000000}}""",
        };
}
