# 0109: Data protection keys are kept in Postgres, sealed

Date: 2026-12-18. Status: accepted. Built by issue 395.

## Context

ASP.NET Core data protection makes the keys that protect the sign-in cookie, antiforgery tokens, the state of passkey and Google sign-in, and our OAuth consent tickets. `AddDataProtection()` with nothing else keeps them in a folder of the container (`/home/app/.aspnet/DataProtection-Keys`), which a redeploy throws away. Every key made before is gone, so everyone is signed out and every open sign-in or consent ends.

The authorization server's signing key has the same need and is already kept in Postgres through a port, sealed by the host ([ADR 0080](0080-oauth-authorization-server.md)).

## Decision

1. **The key ring is a table.** `DataProtectionKeys` (no household) holds data protection's friendly name as the key, the key element as text and when it was kept. `IDataProtectionKeyStore` lists every key, oldest first, and keeps one by name; keeping a name that is kept changes nothing, so instances starting together end up with the same keys.
2. **It goes through the bus, as the signing key does.** The host's `IXmlRepository` sends `ListDataProtectionKeys` and `KeepDataProtectionKey` in a scope of its own and waits for the answer, because data protection asks synchronously. Both messages are in the `DataProtection` slice and in the household-scope allow list.
3. **Every key is sealed before it is kept.** An `IXmlEncryptor` seals the element with AES-GCM under a key derived (HKDF-SHA256, info `kungfood-data-protection`) from `DataProtection:KeySecret`, and an `IXmlDecryptor` opens it. A read of the database alone cannot forge a cookie. The secret is its own, not `OAuth:KeySecret`: the AppHost generates and keeps it as the parameter `data-protection-key-secret`, and Production must set it as a secret. The host refuses to start when it is missing or shorter than 32 characters.
4. **The application name is fixed** at `kung-food`, so keys do not depend on the content root of a container.
5. **A key that cannot be opened is skipped.** The decryptor throws `CryptographicException`, data protection ignores that key and makes a new one.

## Consequences

1. A redeploy keeps everyone signed in.
2. Changing `DataProtection:KeySecret` signs everyone out (their cookies were protected by keys that no longer open); it does not touch the connections an assistant has made, which depend on `OAuth:KeySecret`. Added later: see [ADR 0198](0198-household-model-keys-sealed-in-the-data-source.md).
3. Expired keys are not deleted yet. Data protection makes a key about every 90 days, so the table grows by a row a quarter; pruning is left until it matters.
4. The Web tests have no database: their sites keep keys in memory, and `DataProtectionKeys` in `KungFood.Web.Tests` wires the real ring over a bus that answers from a list.
