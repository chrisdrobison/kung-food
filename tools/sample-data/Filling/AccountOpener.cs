using KungFood.Contracts;
using KungFood.SampleData.Api;
using KungFood.SampleData.Model;

namespace KungFood.SampleData.Filling;

/// <summary>Signs a sample account in, registering it first when it does not exist.</summary>
public static class AccountOpener
{
    public static async Task<Account> OpenAccountAsync(Uri address, HouseholdData data, Tally tally)
    {
        var api = new ApiClient(address);
        var signedIn = await api.TryPostAsync(
            "/api/auth/sign-in/password",
            new PasswordCredentials(data.Email, data.Password)
        );
        if (signedIn)
            tally.CountKept();
        else
        {
            await api.PostAsync(
                "/api/auth/register/password",
                new PasswordRegistration(data.Email, data.DisplayName, data.Password),
                $"Registering {data.Email}"
            );
            tally.CountAdded();
        }

        var households = await api.PostAsync<List<HouseholdDetail>>(
            "/api/households",
            null,
            $"The household of {data.Email}"
        );
        var household = households[0];
        var name = data.HouseholdName ?? household.Name;
        if (household.Name != name)
            await api.PutAsync(
                $"/api/households/{household.Id}",
                new HouseholdChanges(name),
                $"Naming the household {name}"
            );
        return new Account(api, data, household.Id, name);
    }
}
