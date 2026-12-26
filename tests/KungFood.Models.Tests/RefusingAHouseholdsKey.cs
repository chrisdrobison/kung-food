using System.Net;
using KungFood.Domain.Models;
using KungFood.StandIns;

namespace KungFood.Models.Tests;

/// <summary>Which failures of a household's call are the key's, and that none of them shows the key.</summary>
public class RefusingAHouseholdsKey
{
    private const string Key = HouseholdGatewayHost.Key;

    [Test]
    [Arguments(
        400,
        """{"type":"error","error":{"type":"invalid_request_error","message":"You have reached your specified API usage limits. You will regain access on 2027-01-01."}}"""
    )]
    [Arguments(
        429,
        """{"type":"error","error":{"type":"rate_limit_error","message":"no","details":{"error_code":"enforced_spend_limit_reached"}}}"""
    )]
    public async Task An_Anthropic_account_at_its_spending_limit_is_out_of_credit(
        int status,
        string body
    ) =>
        await AssertFaultAsync(
            HouseholdModelProvider.Anthropic,
            status,
            body,
            HouseholdModelKeyFault.OutOfCredit
        );

    [Test]
    [Arguments(401, "no", HouseholdModelKeyFault.Refused)]
    [Arguments(403, "no", HouseholdModelKeyFault.Refused)]
    [Arguments(402, "no", HouseholdModelKeyFault.OutOfCredit)]
    [Arguments(400, "Your credit balance is too low.", HouseholdModelKeyFault.OutOfCredit)]
    [Arguments(400, "no", null)]
    [Arguments(404, "no", null)]
    [Arguments(429, "no", null)]
    [Arguments(500, "no", null)]
    public async Task Anthropic_failures_are_told_apart(
        int status,
        string message,
        HouseholdModelKeyFault? fault
    ) =>
        await AssertFaultAsync(
            HouseholdModelProvider.Anthropic,
            status,
            $$$"""{"type":"error","error":{"type":"invalid_request_error","message":"{{{message}}}"}}""",
            fault
        );

    [Test]
    [Arguments(401, HouseholdModelKeyFault.Refused)]
    [Arguments(403, HouseholdModelKeyFault.Refused)]
    [Arguments(402, HouseholdModelKeyFault.OutOfCredit)]
    [Arguments(400, null)]
    [Arguments(404, null)]
    [Arguments(429, null)]
    [Arguments(500, null)]
    public async Task Bedrock_failures_are_told_apart(int status, HouseholdModelKeyFault? fault) =>
        await AssertFaultAsync(
            HouseholdModelProvider.Bedrock,
            status,
            """{"message":"no"}""",
            fault
        );

    [Test]
    [Arguments(401, "no", HouseholdModelKeyFault.Refused)]
    [Arguments(403, "no", HouseholdModelKeyFault.Refused)]
    [Arguments(402, "no", HouseholdModelKeyFault.OutOfCredit)]
    [Arguments(429, "insufficient_quota", HouseholdModelKeyFault.OutOfCredit)]
    [Arguments(404, "no", HouseholdModelKeyFault.NotFound)]
    [Arguments(429, "rate_limit_exceeded", null)]
    [Arguments(500, "no", null)]
    public async Task OpenAI_failures_are_told_apart(
        int status,
        string code,
        HouseholdModelKeyFault? fault
    ) =>
        await AssertFaultAsync(
            HouseholdModelProvider.OpenAI,
            status,
            BuildOpenAIError(code),
            fault
        );

    [Test]
    [Arguments(401, "no", HouseholdModelKeyFault.Refused)]
    [Arguments(403, "no", HouseholdModelKeyFault.Refused)]
    [Arguments(402, "no", HouseholdModelKeyFault.OutOfCredit)]
    [Arguments(429, "insufficient_quota", HouseholdModelKeyFault.OutOfCredit)]
    [Arguments(404, "no", HouseholdModelKeyFault.NotFound)]
    [Arguments(429, "rate_limit_exceeded", null)]
    [Arguments(500, "no", null)]
    public async Task Compatible_service_failures_are_told_apart_and_the_call_is_made_once(
        int status,
        string code,
        HouseholdModelKeyFault? fault
    )
    {
        await using var service = await StandInChatCompletions.StartAsync(
            "",
            status,
            https: true,
            errorBody: BuildOpenAIError(code)
        );
        var key = HouseholdGatewayHost.MakeKey(
            HouseholdModelProvider.OpenAICompatible,
            address: service.Address.ToString()
        );

        var outcome = await HouseholdGatewayHost.Create().AskDishAsync(key);

        await AssertOutcomeAsync(outcome, fault);
        await Assert.That(service.Requests.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(
        400,
        """{"object":"error","message":"Invalid model: household/model-1","type":"invalid_request_error","code":"1500"}""",
        HouseholdModelKeyFault.NotFound
    )]
    [Arguments(400, """{"type":"invalid_model"}""", HouseholdModelKeyFault.NotFound)]
    [Arguments(
        400,
        """{"detail":"The model household/model-1 does not exist."}""",
        HouseholdModelKeyFault.NotFound
    )]
    [Arguments(
        429,
        """{"error":{"message":"Your account is not active.","code":"billing_not_active"}}""",
        HouseholdModelKeyFault.OutOfCredit
    )]
    [Arguments(429, """{"code":"insufficient_quota"}""", HouseholdModelKeyFault.OutOfCredit)]
    [Arguments(
        403,
        """{"error":{"message":"Key limit exceeded (total limit).","code":403}}""",
        HouseholdModelKeyFault.OutOfCredit
    )]
    public async Task A_service_that_answers_in_its_own_shape_is_understood(
        int status,
        string body,
        HouseholdModelKeyFault fault
    ) => await AssertFaultAsync(HouseholdModelProvider.OpenAI, status, body, fault);

    [Test]
    [Arguments(
        HouseholdModelProvider.OpenAI,
        """{"error":{"message":"household/model-1 is not a valid model ID","code":400}}""",
        HouseholdModelKeyFault.NotFound
    )]
    [Arguments(
        HouseholdModelProvider.OpenAI,
        """{"error":{"message":"no","type":"invalid_request_error","code":"model_not_found"}}""",
        HouseholdModelKeyFault.NotFound
    )]
    [Arguments(
        HouseholdModelProvider.OpenAI,
        """{"error":{"message":"The Model `household/model-1` Does Not Exist.","type":"invalid_request_error"}}""",
        HouseholdModelKeyFault.NotFound
    )]
    [Arguments(
        HouseholdModelProvider.OpenAI,
        """{"error":{"message":"That file does not exist.","type":"invalid_request_error"}}""",
        null
    )]
    [Arguments(
        HouseholdModelProvider.OpenAICompatible,
        """{"error":{"message":"household/model-1 is not a valid model ID","code":400}}""",
        HouseholdModelKeyFault.NotFound
    )]
    [Arguments(
        HouseholdModelProvider.OpenAICompatible,
        """{"error":{"message":"no","type":"invalid_request_error","code":"model_not_found"}}""",
        HouseholdModelKeyFault.NotFound
    )]
    [Arguments(
        HouseholdModelProvider.OpenAICompatible,
        """{"error":{"message":"The Model `household/model-1` Does Not Exist.","type":"invalid_request_error"}}""",
        HouseholdModelKeyFault.NotFound
    )]
    [Arguments(
        HouseholdModelProvider.OpenAICompatible,
        """{"error":{"message":"That file does not exist.","type":"invalid_request_error"}}""",
        null
    )]
    public async Task A_400_is_not_found_only_when_it_says_the_model_is_unknown(
        HouseholdModelProvider provider,
        string body,
        HouseholdModelKeyFault? fault
    )
    {
        if (provider == HouseholdModelProvider.OpenAI)
        {
            await AssertFaultAsync(provider, 400, body, fault);
            return;
        }

        await using var service = await StandInChatCompletions.StartAsync(
            "",
            400,
            https: true,
            errorBody: body
        );
        var key = HouseholdGatewayHost.MakeKey(provider, address: service.Address.ToString());

        var outcome = await HouseholdGatewayHost.Create().AskDishAsync(key);

        await AssertOutcomeAsync(outcome, fault);
        await Assert.That(service.Requests.Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_address_that_is_not_public_is_not_called()
    {
        await using var service = await StandInChatCompletions.StartAsync("{}", https: true);
        var key = HouseholdGatewayHost.MakeKey(
            HouseholdModelProvider.OpenAICompatible,
            address: service.Address.ToString()
        );

        var outcome = await HouseholdGatewayHost.Create(allowLoopback: false).AskDishAsync(key);

        await AssertOutcomeAsync(outcome, HouseholdModelKeyFault.AddressNotPublic);
        await Assert.That(service.Requests).IsEmpty();
    }

    [Test]
    [Arguments(401)]
    [Arguments(500)]
    public async Task A_service_that_echoes_the_key_gets_neither_it_nor_its_words_into_a_log_or_an_outcome(
        int status
    )
    {
        const string Words = "stand-in-says-no";
        await using var service = await StandInChatCompletions.StartAsync(
            "",
            status,
            https: true,
            errorBody: $$$"""{"error":{"message":"{{{Words}}} {{{Key}}}"}}"""
        );
        var logs = new CollectedLogs();
        var key = HouseholdGatewayHost.MakeKey(
            HouseholdModelProvider.OpenAICompatible,
            address: service.Address.ToString()
        );

        var outcome = await HouseholdGatewayHost.Create(logs: logs).AskDishAsync(key);

        var written = string.Join('\n', logs.Lines) + outcome;
        await Assert.That(logs.Lines).IsNotEmpty();
        await Assert.That(written).DoesNotContain(Key);
        await Assert.That(written).DoesNotContain(Words);
    }

    [Test]
    public async Task An_answer_that_does_not_fit_says_so_without_repeating_it()
    {
        await using var service = await StandInChatCompletions.StartAsync(
            $$"""{"{{Key}}":1}""",
            https: true
        );
        var key = HouseholdGatewayHost.MakeKey(
            HouseholdModelProvider.OpenAICompatible,
            address: service.Address.ToString()
        );

        var outcome = await HouseholdGatewayHost.Create().AskDishAsync(key);

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.NonConforming);
        await Assert.That(outcome.Reason).DoesNotContain(Key);
    }

    private static string BuildOpenAIError(string code) =>
        $$$"""{"error":{"message":"no","type":"{{{code}}}","code":"{{{code}}}"}}""";

    private static async Task AssertFaultAsync(
        HouseholdModelProvider provider,
        int status,
        string body,
        HouseholdModelKeyFault? fault
    )
    {
        var network = new RecordingHandler(body, (HttpStatusCode)status);

        var outcome = await HouseholdGatewayHost
            .Create(provider, network)
            .AskDishAsync(HouseholdGatewayHost.MakeKey(provider));

        await AssertOutcomeAsync(outcome, fault);
        await Assert.That(network.Requests.Count).IsEqualTo(1);
    }

    private static async Task AssertOutcomeAsync(
        ModelOutcome<Dish> outcome,
        HouseholdModelKeyFault? fault
    )
    {
        await Assert
            .That(outcome.Kind)
            .IsEqualTo(
                fault is null ? ModelOutcomeKind.Unavailable : ModelOutcomeKind.KeyNotUsable
            );
        await Assert.That(outcome.Fault).IsEqualTo(fault);
        await Assert.That(outcome.Usage).IsNull();
    }
}
