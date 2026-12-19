# Admin

Who has authority over the whole server, and the back office's own reads. Decision: [ADR 0134](../../../doc/decisions/0134-instance-admin.md); the plan is [11](../../../doc/plans/11-instance-admin.md). An instance admin is not a household Owner and never sees household content.

## Rules

1. The account handlers (`RegisterAccount`, `RegisterAccountWithPassword`, `SignInWithExternalLogin`) decide whether a new account *may* become the first admin through `FirstAdminRule` (`Admin:FirstAdminEmail`), and pass the answer to `IAccountRepository.RegisterAsync`. The repository grants it only when `InstanceAdmins` is empty, in the account's transaction under an advisory lock.
2. `IsInstanceAdmin` is the only question the `InstanceAdmin` policy asks. Every other admin message in this slice is reached only through that policy, so its handler does not check again.
3. Both messages carry no `Caller` and are allow-listed in `HouseholdScopeAllowList`: the server's admins belong to no household.
4. Nothing here reads a household's recipes, plans, lists, photos, comments or pantry. Counts and usage only.

## Where things are

`AdminHandlers`, `AdminController` (`GET /api/admin/overview`). `InstanceAdminPolicy` and its handler are in `KungFood.Web/Auth/`; a refusal answers 404 for a signed-in account and for nobody alike. `grant-admin` is in `KungFood.DataSources.Postgres/Admin/` and run by the migrator. Web app: `layout/AdminLayout.vue`, `pages/AdminOverviewPage.vue` and `pages/NotFoundPage.vue`; the router guard in `features/session/sessionGuard.ts` shows the not-found page to anyone who is not an admin.
