using System.Security.Cryptography;
using System.Text;
using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.Models;

/// <summary>A household's own model key, kept sealed (issue 601).</summary>
public class KeepingAHouseholdModelKey
{
    private const string Key = "test-key-not-real";

    // A public literal, so saving it needs no name resolution.
    private const string Address = "https://8.8.8.8/v1";
    private const string Model = "household/model-1";

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task One_An_owner_saves_a_key_and_reads_about_it_without_the_key()
    {
        var sam = await App.CreateHouseholdAsync();
        var saved = await SaveAsync(sam, HouseholdModelProvider.Anthropic, Key);
        var read = await App.GetModelKeyAsync(sam);

        await Assert.That(read).IsEqualTo(saved.Value);
        await Assert.That(read!.Provider).IsEqualTo(HouseholdModelProvider.Anthropic);
        await Assert.That(read.HasKey).IsTrue();
        await Assert.That(read.NeedsSavingAgain).IsFalse();
        await Assert.That(read.SavedAt).IsEqualTo(App.Clock.GetUtcNow());
        await Assert.That($"{saved.Value} {read}").DoesNotContain(Key);
    }

    [Test]
    public async Task Two_The_row_in_the_database_does_not_hold_the_key_and_each_save_seals_it_anew()
    {
        var sam = await App.CreateHouseholdAsync();

        await SaveAsync(sam, HouseholdModelProvider.Anthropic, Key);
        var first = await ReadSealedKeyAsync(sam);
        await SaveAsync(sam, HouseholdModelProvider.Anthropic, Key);
        var second = await ReadSealedKeyAsync(sam);

        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        var row = await Databases.QueryScalarAsync<string>(
            admin,
            "SELECT row_to_json(k)::text FROM \"HouseholdModelKeys\" k WHERE \"HouseholdId\" = @household",
            ("household", sam.HouseholdId)
        );
        await Assert.That(row).DoesNotContain(Key);
        await Assert.That(first.AsSpan().IndexOf(Encoding.UTF8.GetBytes(Key))).IsEqualTo(-1);
        await Assert.That(Convert.ToHexString(second)).IsNotEqualTo(Convert.ToHexString(first));
    }

    [Test]
    public async Task Three_Saving_another_providers_key_replaces_the_one_there()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveAsync(sam, HouseholdModelProvider.Anthropic, Key);

        await SaveAsync(sam, HouseholdModelProvider.Bedrock, Key, "us-east-1");

        var read = await App.GetModelKeyAsync(sam);
        await Assert.That(read!.Provider).IsEqualTo(HouseholdModelProvider.Bedrock);
        await Assert.That(read.Region).IsEqualTo("us-east-1");
        await Assert.That(read.NeedsSavingAgain).IsFalse();
        await Assert.That(await CountRowsAsync(sam)).IsEqualTo(1);
    }

    [Test]
    public async Task Four_A_member_who_is_not_an_owner_is_refused_and_nothing_changes()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var asMember = await alex.JoinAsync(App, sam);
        await SaveAsync(sam.Caller, HouseholdModelProvider.Anthropic, Key);
        var kept = await App.GetModelKeyAsync(sam.Caller);

        var read = await App.Send<Result<SavedHouseholdModelKey?>>(
            new GetHouseholdModelKey(asMember)
        );
        var saved = await SaveAsync(asMember, HouseholdModelProvider.OpenAI, "test-other-key");
        var invalid = await SaveAsync(asMember, HouseholdModelProvider.OpenAI, null);
        var removed = await App.Send<Result>(new RemoveHouseholdModelKey(asMember));

        await Assert.That(read.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(saved.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(invalid.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(removed.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(await App.GetModelKeyAsync(sam.Caller)).IsEqualTo(kept);
    }

    [Test]
    public async Task A_household_that_is_not_there_is_refused_before_anything_about_the_key()
    {
        var nobody = new Caller(Guid.NewGuid(), Guid.NewGuid());

        var saved = await SaveAsync(nobody, HouseholdModelProvider.OpenAI, null);

        await Assert.That(saved.HasError<NoSuchHousehold>()).IsTrue();
    }

    [Test]
    public async Task Five_One_households_key_is_not_anothers()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        await SaveAsync(sam, HouseholdModelProvider.Anthropic, Key);

        var none = await App.GetModelKeyAsync(alex);
        await SaveAsync(alex, HouseholdModelProvider.OpenAI, Key);
        await App.Send<Result>(new RemoveHouseholdModelKey(alex));
        var removedAgain = await App.Send<Result>(new RemoveHouseholdModelKey(alex));

        await Assert.That(none).IsNull();
        await Assert.That(removedAgain.IsSuccess).IsTrue();
        await Assert.That(await App.GetModelKeyAsync(alex)).IsNull();
        await Assert
            .That((await App.GetModelKeyAsync(sam))!.Provider)
            .IsEqualTo(HouseholdModelProvider.Anthropic);
    }

    [Test]
    [Arguments("\"Address\" = 'https://1.1.1.1/v1'")]
    [Arguments("\"Model\" = 'another/model'")]
    [Arguments("\"Model\" = NULL")]
    [Arguments("\"Provider\" = 'OpenAI'")]
    [Arguments("\"Provider\" = 'Elsewhere'")]
    [Arguments("\"Provider\" = '3'")]
    [Arguments("\"Region\" = 'us-east-1'")]
    [Arguments("\"SealedKey\" = '\\x0102'")]
    [Arguments("\"SealedKey\" = NULL")]
    public async Task Six_A_row_changed_in_the_database_needs_saving_again(string change)
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveAsync(sam, HouseholdModelProvider.OpenAICompatible, Key, address: Address);

        await ChangeRowAsync(sam, change);

        await Assert.That((await App.GetModelKeyAsync(sam))!.NeedsSavingAgain).IsTrue();
        await Assert.That((await FindStoredAsync(sam))!.Key).IsNull();
    }

    [Test]
    public async Task Six_The_address_of_a_service_with_no_key_is_sealed_too()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveAsync(sam, HouseholdModelProvider.OpenAICompatible, null, address: Address);

        await ChangeRowAsync(sam, "\"Address\" = 'https://1.1.1.1/v1'");

        await Assert.That((await App.GetModelKeyAsync(sam))!.NeedsSavingAgain).IsTrue();
    }

    [Test]
    public async Task Six_A_provider_this_version_does_not_know_is_read_as_no_provider()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveAsync(sam, HouseholdModelProvider.Anthropic, Key);

        await ChangeRowAsync(sam, "\"Provider\" = 'Elsewhere'");

        var read = await App.GetModelKeyAsync(sam);
        await Assert.That(read!.Provider).IsNull();
        await Assert.That(read.HasKey).IsTrue();
    }

    [Test]
    public async Task A_key_sealed_before_a_model_was_kept_still_opens()
    {
        var sam = await App.CreateHouseholdAsync();
        await InsertEarlierRowAsync(sam, HouseholdModelProvider.Anthropic);

        var stored = await FindStoredAsync(sam);

        await Assert.That(stored!.Saved.NeedsSavingAgain).IsFalse();
        await Assert.That(stored.Key!.Secret!.Value).IsEqualTo(Key);
    }

    [Test]
    public async Task An_OpenAI_key_saved_with_no_model_needs_saving_again()
    {
        var sam = await App.CreateHouseholdAsync();
        await InsertEarlierRowAsync(sam, HouseholdModelProvider.OpenAI);

        var read = await App.GetModelKeyAsync(sam);

        await Assert.That(read!.NeedsSavingAgain).IsTrue();
        await Assert.That(read.HasKey).IsTrue();
    }

    [Test]
    public async Task The_model_an_owner_names_is_kept_with_the_key()
    {
        var sam = await App.CreateHouseholdAsync();

        var saved = await SaveAsync(sam, HouseholdModelProvider.OpenAI, Key);
        var stored = await FindStoredAsync(sam);

        await Assert.That(saved.Value.Model).IsEqualTo(Model);
        await Assert.That(stored!.Saved.Model).IsEqualTo(Model);
        await Assert.That(stored.Key!.Model).IsEqualTo(Model);
    }

    [Test]
    public async Task An_address_that_is_not_public_is_refused_and_nothing_is_kept()
    {
        var sam = await App.CreateHouseholdAsync();

        var refused = await SaveAsync(
            sam,
            HouseholdModelProvider.OpenAICompatible,
            Key,
            address: "https://10.0.0.5/v1"
        );

        var invalid = refused.Errors.OfType<ModelKeyInvalid>().Single();
        await Assert.That(invalid.Field).IsEqualTo(ModelKeyField.Address);
        await Assert.That(invalid.Reason).IsEqualTo(ModelKeyProblemReason.NotPublic);
        await Assert.That(await App.GetModelKeyAsync(sam)).IsNull();
    }

    [Test]
    public async Task Six_A_sealed_key_copied_to_another_household_does_not_open()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        await SaveAsync(sam, HouseholdModelProvider.Anthropic, Key);

        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "INSERT INTO \"HouseholdModelKeys\" (\"HouseholdId\", \"Provider\", \"Region\", \"Address\", \"SealedKey\", \"SavedAt\") SELECT @other, \"Provider\", \"Region\", \"Address\", \"SealedKey\", \"SavedAt\" FROM \"HouseholdModelKeys\" WHERE \"HouseholdId\" = @household",
            ("household", sam.HouseholdId),
            ("other", alex.HouseholdId)
        );

        await Assert.That((await App.GetModelKeyAsync(alex))!.NeedsSavingAgain).IsTrue();
        await Assert.That((await App.GetModelKeyAsync(sam))!.NeedsSavingAgain).IsFalse();
    }

    [Test]
    public async Task Seven_A_key_sealed_under_another_secret_needs_saving_again_and_saving_clears_it()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveUnderAnotherSecretAsync(sam);

        var before = await App.GetModelKeyAsync(sam);
        await SaveAsync(sam, HouseholdModelProvider.Anthropic, Key);
        var after = await App.GetModelKeyAsync(sam);

        await Assert.That(before!.NeedsSavingAgain).IsTrue();
        await Assert.That(after!.NeedsSavingAgain).IsFalse();
    }

    [Test]
    public async Task Eight_A_key_that_cannot_be_kept_is_refused_and_the_one_saved_before_stays()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveAsync(sam, HouseholdModelProvider.Anthropic, Key);
        var kept = await App.GetModelKeyAsync(sam);

        var refused = await SaveAsync(sam, HouseholdModelProvider.Bedrock, Key);

        var invalid = refused.Errors.OfType<ModelKeyInvalid>().Single();
        await Assert.That(invalid.Field).IsEqualTo(ModelKeyField.Region);
        await Assert.That(invalid.Reason).IsEqualTo(ModelKeyProblemReason.Missing);
        await Assert.That(await App.GetModelKeyAsync(sam)).IsEqualTo(kept);
    }

    [Test]
    public async Task Nine_An_OpenAI_compatible_service_may_have_no_key()
    {
        var sam = await App.CreateHouseholdAsync();

        await SaveAsync(sam, HouseholdModelProvider.OpenAICompatible, null, address: Address);

        var read = await App.GetModelKeyAsync(sam);
        await Assert.That(read!.Address).IsEqualTo(Address);
        await Assert.That(read.HasKey).IsFalse();
        await Assert.That(read.NeedsSavingAgain).IsFalse();
    }

    [Test]
    public async Task Ten_Deleting_the_household_removes_its_key()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        await SaveAsync(sam.Caller, HouseholdModelProvider.Anthropic, Key);
        var name = (await App.Send<Result<Household>>(new GetHousehold(sam.Caller))).Value.Name;

        var asked = await App.Send<Result>(
            new DeleteOwnHousehold(sam.Caller, name, App.Clock.GetUtcNow())
        );

        await Assert.That(asked.IsSuccess).IsTrue();
        await Eventually.MustHoldAsync(
            async () => await CountRowsAsync(sam.Caller) == 0,
            "the household's model key to be gone"
        );
    }

    private Task<Result<SavedHouseholdModelKey>> SaveAsync(
        Caller who,
        HouseholdModelProvider provider,
        string? key,
        string? region = null,
        string? address = null
    ) =>
        App.Send<Result<SavedHouseholdModelKey>>(
            new SaveHouseholdModelKey(
                who,
                provider,
                key is null ? null : new ModelKeySecret(key),
                region,
                address,
                provider is HouseholdModelProvider.OpenAI or HouseholdModelProvider.OpenAICompatible
                    ? Model
                    : null
            )
        );

    private async Task<byte[]> ReadSealedKeyAsync(Caller who)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<byte[]>(
            admin,
            "SELECT \"SealedKey\" FROM \"HouseholdModelKeys\" WHERE \"HouseholdId\" = @household",
            ("household", who.HouseholdId)
        );
    }

    private async Task<long> CountRowsAsync(Caller who)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<long>(
            admin,
            "SELECT count(*) FROM \"HouseholdModelKeys\" WHERE \"HouseholdId\" = @household",
            ("household", who.HouseholdId)
        );
    }

    private async Task ChangeRowAsync(Caller who, string change)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            $"UPDATE \"HouseholdModelKeys\" SET {change} WHERE \"HouseholdId\" = @household",
            ("household", who.HouseholdId)
        );
    }

    private Task<StoredHouseholdModelKey?> FindStoredAsync(Caller who) =>
        App.UsePortAsync<IHouseholdModelKeyRepository, StoredHouseholdModelKey?>(keys =>
            keys.FindAsync(who.HouseholdId)
        );

    /// <summary>Writes a row as the first version sealed it: nonce, tag, cipher, authenticated with household, provider, region and address.</summary>
    private async Task InsertEarlierRowAsync(Caller who, HouseholdModelProvider provider)
    {
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data, Encoding.UTF8);
        writer.Write(who.HouseholdId.ToByteArray());
        writer.Write(true);
        writer.Write(provider.ToString());
        writer.Write(false);
        writer.Write(false);
        writer.Flush();
        var plain = Encoding.UTF8.GetBytes(Key);
        var sealedKey = new byte[12 + 16 + plain.Length];
        RandomNumberGenerator.Fill(sealedKey.AsSpan(0, 12));
        using var aes = new AesGcm(TestModelKeys.SealingKey, 16);
        aes.Encrypt(
            sealedKey.AsSpan(0, 12),
            plain,
            sealedKey.AsSpan(28),
            sealedKey.AsSpan(12, 16),
            data.ToArray()
        );
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "INSERT INTO \"HouseholdModelKeys\" (\"HouseholdId\", \"Provider\", \"SealedKey\", \"SavedAt\") VALUES (@household, @provider, @sealed, now())",
            ("household", who.HouseholdId),
            ("provider", provider.ToString()),
            ("sealed", sealedKey)
        );
    }

    private async Task SaveUnderAnotherSecretAsync(Caller who)
    {
        await using var services = await ApplicationHost.Build(
            App.System,
            Encoding.ASCII.GetBytes("test-other-sealing-key-not-real!")
        );
        await using var scope = services.CreateAsyncScope();
        HouseholdModelKey.TryMake(
            HouseholdModelProvider.Anthropic,
            new ModelKeySecret(Key),
            null,
            null,
            null,
            out var made
        );
        await scope
            .ServiceProvider.GetRequiredService<IHouseholdModelKeyRepository>()
            .SaveAsync(who.HouseholdId, made!, App.Clock.GetUtcNow());
    }
}
