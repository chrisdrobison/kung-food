using KungFood.Application.AccessTokens;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Calendar;
using KungFood.Application.DataProtection;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Application.OAuth;
using KungFood.Application.PublicCookbooks;
using KungFood.Application.Storage;
using KungFood.Repositories;

namespace KungFood.Architecture.Tests;

/// <summary>The messages and port methods that work outside a household, each with a reason.</summary>
public static class HouseholdScopeAllowList
{
    private const string AccountBelongsToAPerson =
        "An account belongs to a person, not to a household.";

    private const string PublicLinkNamesTheHousehold =
        "Made by a reader who is not signed in; the token in the address names the household and cookbook and is the only credential.";

    private const string RunByTheServerAboveEveryHousehold =
        "Run by the server itself above every household, never by a member; it reads blob ids and sizes and never their content.";

    public static IReadOnlyDictionary<Type, string> Messages { get; } =
        new Dictionary<Type, string>
        {
            [typeof(ListPasskeys)] = AccountBelongsToAPerson,
            [typeof(StartRegistration)] = AccountBelongsToAPerson,
            [typeof(RecordPasskeyUse)] = AccountBelongsToAPerson,
            [typeof(FindAccountByPasskey)] = AccountBelongsToAPerson,
            [typeof(GetPasskey)] = AccountBelongsToAPerson,
            [typeof(RemovePasskey)] = AccountBelongsToAPerson,
            [typeof(GetAccount)] = AccountBelongsToAPerson,
            [typeof(SignInWithExternalLogin)] =
                "The account exists before any household; a first sign-in starts its first.",
            [typeof(LinkExternalLogin)] = AccountBelongsToAPerson,
            [typeof(ListExternalLogins)] = AccountBelongsToAPerson,
            [typeof(UnlinkExternalLogin)] = AccountBelongsToAPerson,
            [typeof(FindPasswordHashByEmail)] = AccountBelongsToAPerson,
            [typeof(FindPasswordHashByAccount)] = AccountBelongsToAPerson,
            [typeof(RecordPasswordAttempt)] = AccountBelongsToAPerson,
            [typeof(SetPasswordHash)] = AccountBelongsToAPerson,
            [typeof(RemovePassword)] = AccountBelongsToAPerson,
            [typeof(RequestPasswordReset)] =
                "Made by someone who cannot sign in; the email names an account, which belongs to a person, not to a household.",
            [typeof(ResetPassword)] =
                "Made by someone who cannot sign in; the token in the emailed link names the account and is the only credential.",
            [typeof(HasPassword)] = AccountBelongsToAPerson,
            [typeof(RegisterAccountWithPassword)] =
                "The account exists before any household; registering it starts its first.",
            [typeof(RegisterAccount)] =
                "The account exists before any household; registering it starts its first.",
            [typeof(ResolveCaller)] =
                "Runs before there is a caller to scope to; it is how a transport gets one.",
            [typeof(ListHouseholds)] =
                "Answers which households an account has, so it cannot start inside one.",
            [typeof(AcceptInvitation)] =
                "Made by someone who is not a member yet; the token names the household, and accepting is what makes them one.",
            [typeof(ReadCalendarFeed)] =
                "Made by a calendar app that is not signed in; the secret in the address names the household and is the only credential.",
            [typeof(ReadPublicCookbook)] = PublicLinkNamesTheHousehold,
            [typeof(ReadPublicRecipe)] = PublicLinkNamesTheHousehold,
            [typeof(ReadPublicRecipePhotoImage)] = PublicLinkNamesTheHousehold,
            [typeof(CheckAccessTokenPermission)] =
                "Asks only whether the permissions a token was given include one; it reads and changes nothing in any household.",
            [typeof(ResolveAccessToken)] =
                "Made by an assistant that is not signed in; the secret in the Authorization header names the member and household and is the only credential.",
            [typeof(LookUpOAuthClient)] =
                "Made by the authorization server for an app that is not signed in; it reads a public document and no household data.",
            [typeof(GetOAuthConsent)] =
                "The member chooses the household in the answer; the question lists the households the account has, so it cannot start inside one.",
            [typeof(DecideOAuthConsent)] =
                "The household is part of the answer, checked against the account's memberships; it cannot start inside one.",
            [typeof(CheckOAuthGrant)] =
                "Asks whether the account still belongs to the household a grant was made in; it reads and changes nothing in it.",
            [typeof(ListOAuthConnections)] =
                "A member's connections span the households they allowed a client in, so the question cannot start inside one.",
            [typeof(EndOAuthConnection)] =
                "Ends the connections of one account, whatever household each was made in, and never another account's.",
            [typeof(EndEarlierOAuthConnections)] =
                "Ends the account's earlier consents of one client in the household just allowed, asked by the authorization endpoint while it signs the member's answer in.",
            [typeof(FindOAuthSigningKey)] = "The server's own key belongs to no household.",
            [typeof(KeepOAuthSigningKey)] = "The server's own key belongs to no household.",
            [typeof(ListDataProtectionKeys)] = "The host's own keys belong to no household.",
            [typeof(KeepDataProtectionKey)] = "The host's own keys belong to no household.",
            [typeof(IsInstanceAdmin)] =
                "Asks whether an account has authority over the whole server, which is above every household.",
            [typeof(GetAdminOverview)] =
                "Counts what the whole server holds for an instance admin, who works above every household; it reads households' names, spend and stored bytes and no household's content.",
            [typeof(ListAdminAccounts)] =
                "Lists the accounts of the whole server for an instance admin, who works above every household; it reads each account's household names and roles and nothing inside a household.",
            [typeof(ListAdminActions)] =
                "Reads the audit log of the whole server for an instance admin, who works above every household; it holds who did what to which account and nothing inside a household.",
            [typeof(GrantAdmin)] =
                "Makes an account an instance admin, which is above every household; the admin who does it is the account that signed in, not a member of a household.",
            [typeof(RevokeAdmin)] =
                "Takes instance admin from an account, which is above every household; the admin who does it is the account that signed in, not a member of a household.",
            [typeof(DisableAccount)] =
                "Disables an account, which belongs to a person and not to a household; the admin who does it is the account that signed in, not a member of a household.",
            [typeof(EnableAccount)] =
                "Enables a disabled account, which belongs to a person and not to a household; the admin who does it is the account that signed in, not a member of a household.",
            [typeof(GetSignUpMode)] =
                "Asks who may create an account on the whole server, for the admin page and for a visitor who has no account or household yet.",
            [typeof(SetSignUpMode)] =
                "Sets who may create an account on the whole server, which is above every household; the admin who does it is the account that signed in, not a member of a household.",
            [typeof(ListSignUpInvites)] =
                "Lists the sign-up invites of the whole server for an instance admin, who works above every household; an invite makes an account and a household of its own and belongs to none.",
            [typeof(CreateSignUpInvite)] =
                "Makes a sign-up invite, which lets a person with no account make one and a household of their own and so belongs to no household; the admin who does it is the account that signed in, not a member of a household.",
            [typeof(RevokeSignUpInvite)] =
                "Withdraws a sign-up invite, which belongs to no household; the admin who does it is the account that signed in, not a member of a household.",
            [typeof(CheckSignUpInvite)] =
                "Asked by a visitor who has no account or household yet, whether the invite's token still works.",
            [typeof(GetAdminHousehold)] =
                "Reads one household of the whole server for an instance admin, who works above every household; it reads what the list of households reads and nothing else inside it.",
            [typeof(ListAdminHouseholds)] =
                "Lists the households of the whole server for an instance admin, who works above every household; it reads names, owners' emails, counts and spend, never a title or anything else inside a household.",
            [typeof(GetServerSettings)] =
                "Reads the settings of the whole server for an instance admin, who works above every household.",
            [typeof(SetHouseholdModelBudget)] =
                "Sets or clears the model budget of the household it names, for an instance admin, who is not a member of it and never reads its content.",
            [typeof(SetServerSettings)] =
                "Sets the default model budget, storage quota and model ceiling of the whole server, which are above every household; the admin who does it is the account that signed in, not a member of a household.",
            [typeof(SetHouseholdStorageQuota)] =
                "Sets the storage quota of the household it names, for an instance admin, who is not a member of it and never reads its content.",
            [typeof(ClearHouseholdStorageQuota)] =
                "Clears the storage quota of the household it names, for an instance admin, who is not a member of it and never reads its content.",
            [typeof(SuspendHousehold)] =
                "Suspends the household it names, for an instance admin, who is not a member of it and never reads its content.",
            [typeof(ResumeHousehold)] =
                "Resumes the household it names, for an instance admin, who is not a member of it and never reads its content.",
            [typeof(DeleteSuspendedHousehold)] =
                "Deletes the household it names, for an instance admin, who is not a member of it and never reads its content.",
            [typeof(PurgeHousehold)] =
                "The job that deletes the household an instance admin asked to delete; it runs above the household, which has no members who may act in it, and removes its content without reading it.",
            [typeof(DeleteAccount)] =
                "Deletes the account it names, the caller's own or, for an instance admin, another's; an account belongs to no one household, and the households it leaves or takes with it are settled in the transaction.",
            [typeof(GetAccountDeletionPreview)] =
                "Names the households deleting the account would delete, by the account's own request or an instance admin's; household names only, never what is inside.",
            [typeof(ListHouseholdDeletionNotices)] =
                "Lists what an account is told about households that no longer exist, so it cannot start inside one.",
            [typeof(DismissHouseholdDeletionNotice)] =
                "Removes one of the account's own notices about a household that no longer exists, so it cannot start inside one.",
            [typeof(StartHouseholdIfNone)] =
                "Starts a household for an account that belongs to none, so it cannot start inside one.",
            [typeof(CheckSignIn)] =
                "Asked when a person signs in and on every request of their session; the account belongs to a person, not to a household.",
            [typeof(RecordSignIn)] =
                "Made when a person signs in, whatever the method; the account belongs to a person, not to a household.",
            [typeof(BackfillStoredBlobs)] = RunByTheServerAboveEveryHousehold,
            [typeof(ReconcileStoredBlobs)] = RunByTheServerAboveEveryHousehold,
            [typeof(SendDueStorageChecks)] = RunByTheServerAboveEveryHousehold,
        };

    public static IReadOnlyList<PortExemption> Ports { get; } =
    [
        new(typeof(IAccountRepository), null, "Accounts belong to people, not to households."),
        new(
            typeof(IInstanceAdminRepository),
            null,
            "Keeps which accounts have authority over the whole server, which is above every household."
        ),
        new(
            typeof(IAdminAccountRepository),
            null,
            "Reads the accounts of the whole server with their household names and roles, for an instance admin, who is above every household."
        ),
        new(
            typeof(IAccountDeletionRepository),
            null,
            "Deletes an account and settles the households it belonged to, in one transaction, so it reads and writes across households by design; it keeps what the account made and reads no household content."
        ),
        new(
            typeof(IHouseholdDeletionNoticeRepository),
            null,
            "Keeps what accounts are told about households that no longer exist; each notice belongs to an account, not to a household."
        ),
        new(
            typeof(IAdminHouseholdRepository),
            null,
            "Reads the households of the whole server with their owners, counts and spend, for an instance admin, who is above every household."
        ),
        new(
            typeof(IAdminOverviewRepository),
            null,
            "Counts and sums the accounts, households, stored bytes and model spend of the whole server, for an instance admin, who is above every household; it reads households' names and no content."
        ),
        new(
            typeof(IModelBudgetRepository),
            null,
            "Keeps the server's default model budget, which is above every household, and a household's own, which an instance admin sets and which is always found by its id."
        ),
        new(
            typeof(IModelCeilingRepository),
            null,
            "Keeps the server's model ceiling and sums the model spend of every household against it, which is above every household."
        ),
        new(
            typeof(IStorageQuotaRepository),
            null,
            "Keeps the server's default storage quota, which is above every household, and a household's own, which an instance admin sets and which is always found by its id."
        ),
        new(
            typeof(IAdminActionRepository),
            null,
            "Reads the audit log of what instance admins did to accounts, which is above every household."
        ),
        new(
            typeof(IServerSettingsRepository),
            null,
            "Keeps the settings of the whole server, which are above every household."
        ),
        new(
            typeof(ISignUpInviteRepository),
            null,
            "Keeps the invites that let a person with no account make one and a household of their own, which are above every household."
        ),
        new(
            typeof(IPasswordResetRepository),
            null,
            "Keeps the reset links of accounts, which belong to people, not to households."
        ),
        new(
            typeof(IEmailSender),
            null,
            "Sends the message it is handed and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IFoodCatalogue),
            null,
            "The food catalogue is reference data shared by every household and holds no household data."
        ),
        new(
            typeof(IDriveFileReader),
            null,
            "Reads a file from the member's Google Drive with the token it is handed and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IProductLookup),
            null,
            "Asks a public product database about a barcode it is handed and keeps nothing, so it has no household data to scope; what a household remembers is IPantryRepository's."
        ),
        new(
            typeof(IImageProcessor),
            null,
            "Works on the bytes it is handed and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IModelGateway),
            null,
            "Sends the text it is handed to a model and keeps nothing; the household's budget and usage are the use case's concern, through IModelUsageRepository."
        ),
        new(
            typeof(IPublicWeb),
            null,
            "Reaches a public address it is handed and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IPageFetcher),
            null,
            "Fetches a public address and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IVideoReader),
            null,
            "Reads a public video and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IClientMetadataSource),
            null,
            "Fetches a client's public metadata document and keeps nothing of any household, so it has no household data to scope."
        ),
        new(
            typeof(IOAuthKeyStore),
            null,
            "Keeps the authorization server's own signing key, which belongs to no household."
        ),
        new(
            typeof(IDataProtectionKeyStore),
            null,
            "Keeps the host's own data protection keys, which belong to no household."
        ),
        new(
            typeof(IOAuthConnectionRepository),
            null,
            "Keeps the consents of an account; each names its household, and an account's connections are listed and ended across all of them."
        ),
        new(
            typeof(IReadableTextExtractor),
            null,
            "Turns the HTML it is handed into text and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IDocumentTextReader),
            null,
            "Reads the bytes it is handed and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IPaprikaRecipeReader),
            null,
            "Reads the bytes it is handed and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IDocumentPictureReader),
            null,
            "Finds the pages or pictures of the bytes it is handed and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IRecipePageReader),
            null,
            "Reads the HTML it is handed and keeps nothing, so it has no household data to scope."
        ),
        new(
            typeof(IBlobInventory),
            null,
            "Lists every household's blobs by id and size, for the checks the server runs above every household; it reads no content."
        ),
        new(
            typeof(IStorageCheckRepository),
            null,
            "Keeps what each storage check found, which the server runs above every household."
        ),
        new(
            typeof(IStoredBlobRepository),
            nameof(IStoredBlobRepository.ListStoredBeforeAsync),
            "Lists the ledger rows of every household, for the reconcile the server runs above them."
        ),
        new(
            typeof(IStoredBlobRepository),
            nameof(IStoredBlobRepository.AddMissingAsync),
            "Adds the rows the backfill found for every household's blobs, for the check the server runs above them."
        ),
        new(
            typeof(IHouseholdRepository),
            nameof(IHouseholdRepository.ListForAccountAsync),
            "Finds the households of one account, so it cannot be given one."
        ),
        new(
            typeof(IHouseholdRepository),
            nameof(IHouseholdRepository.ListNamesByIdsAsync),
            "Reads only the names of other households, the ones that have accepted a household's cookbooks."
        ),
        new(
            typeof(IHouseholdRepository),
            nameof(IHouseholdRepository.StartIfNoneAsync),
            "Starts a household for an account that belongs to none, so the account's memberships are asked across households."
        ),
        new(
            typeof(IInvitationRepository),
            nameof(IInvitationRepository.AcceptAsync),
            "Finds the invitation by its token hash, which names the household, before the account is a member of it."
        ),
        new(
            typeof(IInvitationRepository),
            nameof(IInvitationRepository.IsUsableAsync),
            "Asks by token hash, which names the household, before an account exists to be a member of it."
        ),
        new(
            typeof(ICalendarFeedRepository),
            nameof(ICalendarFeedRepository.FindHouseholdAsync),
            "Finds the feed by the hash of its secret, which names the household, for a calendar app that is not signed in."
        ),
        new(
            typeof(IPublicCookbookLinkRepository),
            nameof(IPublicCookbookLinkRepository.FindByTokenAsync),
            "Finds the link by its token, which names the household and cookbook, for a reader who is not signed in."
        ),
        new(
            typeof(IAccessTokenRepository),
            nameof(IAccessTokenRepository.FindOwnerBySecretHashAsync),
            "Finds the token by the hash of its secret, which names the member and household, for an assistant that is not signed in."
        ),
    ];
}
