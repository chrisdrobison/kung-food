# 0198: A household's model key is sealed in the Postgres data source

Date: 2026-12-25. Status: accepted. Built by issue 601, the first slice of epic 600.

## Context

[ADR 0023](0023-model-gateway.md) left a household's own key to a later slice: it needs encrypted storage. A read or an edit of the database alone must not give the key away, or make the server send it somewhere else. Later the open key has to reach the model gateway.

## Decision

1. **One key per household**, for `Anthropic`, `OpenAI`, `Bedrock` or `OpenAICompatible`, in the table `HouseholdModelKeys`. Saving replaces it. It is never given back.
2. **Sealed in the Postgres data source**, with AES-GCM and a new nonce per save. The host seals the data protection keys ([ADR 0109](0109-data-protection-keys-in-postgres.md)), but the open model key has to reach the gateway, and the host may not see ports. So the host only derives the sealing key and hands it to `AddKungFoodHouseholdModelKeys`.
3. **The sealing key is derived from `DataProtection:KeySecret`** (HKDF-SHA256, info `kungfood-household-model-keys`), so there is nothing new to set.
4. **The household, provider, region and address are authenticated with the key** as associated data. A sealed key copied to another household, or whose address was changed in the database, does not open, so it cannot be pointed at another server.
5. **A key that does not open is reported, not thrown**: the owner reads `needsSavingAgain` and saves it again.
6. **Owners only** read, save and remove it.
7. **Bedrock takes a Bedrock API key only**, not an AWS access key pair: one value, sent in a header, as the other providers take.

## Consequences

1. Changing `DataProtection:KeySecret` makes each household save its model key again.
2. The Migrator has no secret and does not register the keeping of model keys.
3. With no key to seal, as an OpenAI-compatible service may have none, nothing authenticates the address. Added later: see [ADR 0199](0199-asking-with-a-households-own-key.md).
4. Nothing calls a provider with the key yet, and nothing checks that an address is public. Both are later slices of epic 600. Added later: see [ADR 0199](0199-asking-with-a-households-own-key.md).
