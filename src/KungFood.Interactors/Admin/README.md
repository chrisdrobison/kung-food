# Admin

Who has authority over the whole server, and the back office's own reads. Decision: [ADR 0134](../../../doc/decisions/0134-instance-admin.md); the plan is [11](../../../doc/plans/11-instance-admin.md). An instance admin is not a household Owner and never sees household content.

## Rules

1. The account handlers (`RegisterAccount`, `RegisterAccountWithPassword`, `SignInWithExternalLogin`) decide whether a new account *may* become the first admin through `FirstAdminRule` (`Admin:FirstAdminEmail`), and pass the answer to `IAccountRepository.RegisterAsync`. The repository grants it only when `InstanceAdmins` is empty, in the account's transaction under an advisory lock.
2. `IsInstanceAdmin` is the only question the `InstanceAdmin` policy asks. Every other admin message in this slice is reached only through that policy, so its handler does not check again.
3. None of the messages carries a `Caller`; each is allow-listed in `HouseholdScopeAllowList`: the server's admins belong to no household.
4. Nothing here reads a household's recipes, plans, lists, photos, comments or pantry. Counts and usage only.
5. `RecordSignIn` sets the account's `LastSignInAt` to now. The application cookie's `OnSignedIn` event sends it, so passkey, password, Google and registration are one place; the cookie's sliding renewal is not a sign-in. `CreatedAt` is set by `IAccountRepository.RegisterAsync` from the handler's `TimeProvider`. Both are null for an account made before they were kept, and nothing fills them in but a sign-in.
6. `ListAdminAccounts` is reached only through the `InstanceAdmin` policy. The search is trimmed; empty means everyone; otherwise an account matches when its email or display name contains it, ignoring case, with `%`, `_` and `\` read literally (the adapter escapes them). A page is 50 accounts (`AdminAccountPage.Size`); a page below 1 reads as 1; a page past the end is empty with the true total. Order: newest `CreatedAt` first, unknown last, then email.
7. The list reads each account's households and its role in each across every household, in one named method of `AdminAccountRepository` that calls `IgnoreQueryFilters()` on `HouseholdMembers` and `Households`. It reads household names and roles only, never anything inside a household, and is on the Postgres data source's list of such methods.

## Where things are

`AdminHandlers`, `AdminController` (`GET /api/admin/overview`, `GET /api/admin/accounts`), `AdminAccountRepository` in `KungFood.DataSources.Postgres/Admin/`. `InstanceAdminPolicy` and its handler are in `KungFood.Web/Auth/`; a refusal answers 404 for a signed-in account and for nobody alike. `grant-admin` is in `KungFood.DataSources.Postgres/Admin/` and run by the migrator. The cookie event is in `AuthHosting`. Web app: `layout/AdminLayout.vue`, `pages/AdminOverviewPage.vue`, `pages/AdminAccountsPage.vue` and `pages/NotFoundPage.vue`; the router guard in `features/session/sessionGuard.ts` shows the not-found page to anyone who is not an admin.
