# DataProtection

Where the web host keeps the keys of ASP.NET Core data protection, so sign-in cookies, antiforgery tokens, passkey and Google sign-in state and OAuth consent tickets survive a restart. Decision: [ADR 0109](../../../doc/decisions/0109-data-protection-keys-in-postgres.md). The key ring, the sealing and the options are in `KungFood.Web/DataProtection/`; the table is in `KungFood.DataSources.Postgres/DataProtection/`; this slice is the two messages between them.

## Rules

1. A key element arrives sealed by the host and is stored and returned as text; nothing below the host opens or reads it.
2. `KeepDataProtectionKey` keeps a name once: keeping a name that is kept changes nothing, so two hosts starting together share the first key made. `ListDataProtectionKeys` answers every key, oldest first.
3. Both messages carry no `Caller` and are allow-listed in `HouseholdScopeAllowList`: the host's own keys belong to no household.
4. Expired keys are not deleted yet; the table grows by about one row each ninety days.
