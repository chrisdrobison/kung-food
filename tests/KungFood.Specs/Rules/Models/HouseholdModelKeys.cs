using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using Provider = KungFood.Domain.Models.HouseholdModelProvider;

namespace KungFood.Specs.Rules.Models;

/// <summary>What each provider takes of a household's own model key.</summary>
public class HouseholdModelKeys
{
    private const string Key = "test-key-not-real";
    private const string Region = "us-east-1";
    private const string Address = "https://models.example.test/v1";
    private const string Model = "some/model-1";

    [Test]
    [Arguments(Provider.Anthropic, Key, null, null)]
    [Arguments(Provider.OpenAI, Key, null, null)]
    [Arguments(Provider.Bedrock, Key, Region, null)]
    [Arguments(Provider.Bedrock, Key, "us-gov-west-1", null)]
    [Arguments(Provider.OpenAICompatible, Key, null, Address)]
    [Arguments(Provider.OpenAICompatible, null, null, Address)]
    public async Task A_provider_takes_the_parts_it_uses(
        Provider provider,
        string? key,
        string? region,
        string? address
    )
    {
        var problem = Make(provider, key, region, address, out var made);

        await Assert.That(problem).IsNull();
        await Assert.That(made!.Provider).IsEqualTo(provider);
        await Assert.That(made.Secret?.Value).IsEqualTo(key);
        await Assert.That(made.Region).IsEqualTo(region);
        await Assert.That(made.Address).IsEqualTo(address);
    }

    [Test]
    public async Task Values_are_trimmed_and_a_blank_one_is_missing()
    {
        var problem = Make(
            Provider.OpenAICompatible,
            "   ",
            "\t",
            $"  {Address}\n",
            out var keyless
        );
        Make(Provider.Bedrock, $" {Key}\r\n", $" {Region} ", "", out var trimmed);

        await Assert.That(problem).IsNull();
        await Assert.That(keyless!.Secret).IsNull();
        await Assert.That(keyless.Region).IsNull();
        await Assert.That(keyless.Address).IsEqualTo(Address);
        await Assert.That(trimmed!.Secret!.Value).IsEqualTo(Key);
        await Assert.That(trimmed.Region).IsEqualTo(Region);
        await Assert.That(trimmed.Address).IsNull();
    }

    [Test]
    [Arguments(
        Provider.Anthropic,
        null,
        null,
        null,
        ModelKeyField.Key,
        ModelKeyProblemReason.Missing
    )]
    [Arguments(Provider.OpenAI, " ", null, null, ModelKeyField.Key, ModelKeyProblemReason.Missing)]
    [Arguments(
        Provider.Bedrock,
        null,
        Region,
        null,
        ModelKeyField.Key,
        ModelKeyProblemReason.Missing
    )]
    [Arguments(
        Provider.Bedrock,
        Key,
        null,
        null,
        ModelKeyField.Region,
        ModelKeyProblemReason.Missing
    )]
    [Arguments(
        Provider.OpenAICompatible,
        Key,
        null,
        null,
        ModelKeyField.Address,
        ModelKeyProblemReason.Missing
    )]
    [Arguments(
        Provider.Anthropic,
        Key,
        Region,
        null,
        ModelKeyField.Region,
        ModelKeyProblemReason.NotUsed
    )]
    [Arguments(
        Provider.Anthropic,
        Key,
        null,
        Address,
        ModelKeyField.Address,
        ModelKeyProblemReason.NotUsed
    )]
    [Arguments(
        Provider.OpenAI,
        Key,
        Region,
        Address,
        ModelKeyField.Region,
        ModelKeyProblemReason.NotUsed
    )]
    [Arguments(
        Provider.Bedrock,
        Key,
        Region,
        Address,
        ModelKeyField.Address,
        ModelKeyProblemReason.NotUsed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        Key,
        Region,
        Address,
        ModelKeyField.Region,
        ModelKeyProblemReason.NotUsed
    )]
    [Arguments(
        Provider.Anthropic,
        "test key",
        null,
        null,
        ModelKeyField.Key,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.Anthropic,
        "test\nkey",
        null,
        null,
        ModelKeyField.Key,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.Anthropic,
        "test-kéy",
        null,
        null,
        ModelKeyField.Key,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.Bedrock,
        Key,
        "US-EAST-1",
        null,
        ModelKeyField.Region,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.Bedrock,
        Key,
        "us-east",
        null,
        ModelKeyField.Region,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.Bedrock,
        Key,
        "us-east-1.example.test",
        null,
        ModelKeyField.Region,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "http://models.example.test",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "models.example.test/v1",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "/v1",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https:models.example.test",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://sam:word@models.example.test",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://@models.example.test",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://models.example.test/v1?a=b",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://models.example.test/v1?",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://models.example.test/v1#a",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://models.example.test/a b",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://models.example.test\\v1",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.Bedrock,
        Key,
        "us-east-1-and-far-too-many-letters",
        null,
        ModelKeyField.Region,
        ModelKeyProblemReason.TooLong
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://sam\uFF20models.example.test",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://models.example.test\uFF0Fv1",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    [Arguments(
        Provider.OpenAICompatible,
        null,
        null,
        "https://mod\u200Bels.example.test",
        ModelKeyField.Address,
        ModelKeyProblemReason.Malformed
    )]
    public async Task The_first_wrong_part_is_named_with_why(
        Provider provider,
        string? key,
        string? region,
        string? address,
        ModelKeyField field,
        ModelKeyProblemReason reason
    )
    {
        var problem = Make(provider, key, region, address, out var made);

        await Assert.That(problem).IsEqualTo(new ModelKeyProblem(field, reason));
        await Assert.That(made).IsNull();
    }

    [Test]
    public async Task A_key_is_at_most_4096_characters_and_an_address_at_most_500()
    {
        var longest = "https://models.example.test/".PadRight(500, 'a');

        var key = Make(Provider.Anthropic, new string('k', 4096), null, null, out _);
        var longKey = Make(Provider.Anthropic, new string('k', 4097), null, null, out _);
        var address = Make(Provider.OpenAICompatible, null, null, longest, out _);
        var longAddress = Make(Provider.OpenAICompatible, null, null, longest + "a", out _);

        await Assert.That(key).IsNull();
        await Assert
            .That(longKey)
            .IsEqualTo(new ModelKeyProblem(ModelKeyField.Key, ModelKeyProblemReason.TooLong));
        await Assert.That(address).IsNull();
        await Assert
            .That(longAddress)
            .IsEqualTo(new ModelKeyProblem(ModelKeyField.Address, ModelKeyProblemReason.TooLong));
    }

    [Test]
    [Arguments(Provider.OpenAI, null)]
    [Arguments(Provider.OpenAICompatible, Address)]
    public async Task OpenAI_and_a_compatible_service_take_the_model_the_household_names(
        Provider provider,
        string? address
    )
    {
        var problem = MakeWithModel(provider, Key, null, address, $" {Model}\n", out var made);

        await Assert.That(problem).IsNull();
        await Assert.That(made!.Model).IsEqualTo(Model);
    }

    [Test]
    [Arguments(Provider.OpenAI, null, null, null, ModelKeyProblemReason.Missing)]
    [Arguments(Provider.OpenAICompatible, null, Address, "  ", ModelKeyProblemReason.Missing)]
    [Arguments(Provider.Anthropic, null, null, Model, ModelKeyProblemReason.NotUsed)]
    [Arguments(Provider.Bedrock, Region, null, Model, ModelKeyProblemReason.NotUsed)]
    [Arguments(Provider.OpenAI, null, null, "some model", ModelKeyProblemReason.Malformed)]
    [Arguments(Provider.OpenAI, null, null, "modèle", ModelKeyProblemReason.Malformed)]
    public async Task A_wrong_model_is_named_with_why(
        Provider provider,
        string? region,
        string? address,
        string? model,
        ModelKeyProblemReason reason
    )
    {
        var problem = MakeWithModel(provider, Key, region, address, model, out var made);

        await Assert.That(problem).IsEqualTo(new ModelKeyProblem(ModelKeyField.Model, reason));
        await Assert.That(made).IsNull();
    }

    [Test]
    public async Task A_model_name_is_at_most_200_characters()
    {
        var longest = MakeWithModel(Provider.OpenAI, Key, null, null, new string('m', 200), out _);
        var longer = MakeWithModel(Provider.OpenAI, Key, null, null, new string('m', 201), out _);

        await Assert.That(longest).IsNull();
        await Assert
            .That(longer)
            .IsEqualTo(new ModelKeyProblem(ModelKeyField.Model, ModelKeyProblemReason.TooLong));
    }

    [Test]
    public async Task The_address_is_named_before_the_model()
    {
        var problem = MakeWithModel(Provider.OpenAICompatible, Key, null, null, null, out _);

        await Assert
            .That(problem)
            .IsEqualTo(new ModelKeyProblem(ModelKeyField.Address, ModelKeyProblemReason.Missing));
    }

    [Test]
    public async Task Nothing_that_carries_the_key_prints_it()
    {
        Make(Provider.Anthropic, Key, null, null, out var made);
        var saved = new SavedHouseholdModelKey(
            Provider.Anthropic,
            null,
            null,
            null,
            true,
            DateTimeOffset.UnixEpoch,
            false
        );
        object[] carriers =
        [
            new ModelKeySecret(Key),
            made!,
            new StoredHouseholdModelKey(saved, made),
            new SaveHouseholdModelKey(
                new Caller(Guid.NewGuid(), Guid.NewGuid()),
                Provider.Anthropic,
                new ModelKeySecret(Key),
                null,
                null,
                null
            ),
        ];

        foreach (var carrier in carriers)
            await Assert.That(carrier.ToString()).DoesNotContain(Key);
    }

    /// <summary>Makes a key, naming a model where the provider needs one.</summary>
    private static ModelKeyProblem? Make(
        Provider provider,
        string? key,
        string? region,
        string? address,
        out HouseholdModelKey? made
    ) =>
        MakeWithModel(
            provider,
            key,
            region,
            address,
            provider is Provider.OpenAI or Provider.OpenAICompatible ? Model : null,
            out made
        );

    private static ModelKeyProblem? MakeWithModel(
        Provider provider,
        string? key,
        string? region,
        string? address,
        string? model,
        out HouseholdModelKey? made
    ) =>
        HouseholdModelKey.TryMake(
            provider,
            key is null ? null : new ModelKeySecret(key),
            region,
            address,
            model,
            out made
        );
}
