# 0006: ASP.NET Core Identity stays in the transport

Date: 2026-12-07. Status: accepted. Decided by the owner.

## Context

Passkey sign-in (issue 42) first used Identity's EF Core stores. That put `AccountUser`, an `IdentityUser<Guid>`, in `KungFood.DataSources.Postgres`, with Identity's tables and packages, and `AuthController` named it in `SignInManager<AccountUser>` and `UserManager<AccountUser>`. A data source carried an ASP.NET Core Identity concern and leaked its type into the transport, against decision 0004. The owner would not accept that leak.

## Decision

1. ASP.NET Core Identity lives in `KungFood.Web/Auth` only. It runs the WebAuthn ceremony and issues the session cookie, and that is all.
2. Identity's user type is `SessionAccount`, owned by the transport and never stored. It is not the Domain `Account`, so Domain is not bent to Identity's expectations.
3. `AccountStore` implements `IUserStore<SessionAccount>` and `IUserPasskeyStore<SessionAccount>`. Each member sends an Application message over `IMessageBus` and maps the Domain `Account` and `Passkey` to and from `SessionAccount` and `UserPasskeyInfo`. Members Identity does not call on the passkey path throw `NotSupportedException`.
4. `RegisterAccount` stores an account and its first passkey in one repository call and one transaction. The controller no longer creates an account and then compensates when saving the passkey fails.
5. The Postgres data source has plain EF entities (`Account`, `Passkey`, tables `Accounts` and `AccountPasskeys`) and an `internal sealed AccountRepository` that maps them to Domain records. It has no Identity package.
6. Architecture tests enforce it: only `Program.cs` in `KungFood.Web` names `KungFood.DataSources`, `KungFood.Web` does not reference `KungFood.Repositories`, no other project resolves a package with `Identity` in its name, and no source outside `KungFood.Web` uses `Microsoft.AspNetCore.Identity`.

## Consequences

1. We own the store code and the passkey row schema, including mapping every `UserPasskeyInfo` property (credential id, public key, sign count, transports, flags, attestation object, client data JSON, AAGUID, name) and keeping the sign count current after each sign-in.
2. Identity's user validation looks names up in the store, which we do not support, so the validator is removed; our rules for an account's details are the handlers'.
3. Adding a passkey to an existing account, renaming and listing passkeys need new use cases; the store can already list, find and remove them, but `AddOrUpdatePasskeyAsync` only records the state of a passkey the account has.
4. Identity's tables and migrations are gone, so the unmerged `Accounts` migration was regenerated with only the columns we use.

## Not chosen

1. Identity's EF Core stores (`Microsoft.AspNetCore.Identity.EntityFrameworkCore`): rejected, because they put an Identity type and package in the data source.
2. Kept in reserve: drop Identity and use a standalone WebAuthn library with our own cookie session, if the custom store proves unworkable.
