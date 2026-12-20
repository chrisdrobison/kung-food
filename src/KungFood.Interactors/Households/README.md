# Households

The tenant every other slice belongs to, and who may change it. Members join by invitation (see Invitations); a new account starts a household it owns.

## Rules

1. A household's name is cleaned and checked by `HouseholdRules` (Domain, pure): trimmed, not empty, at most `NameMaxLength` (100) characters, the same limit as an eater's and an account's display name. `Household.StartedBy` names a household through `HouseholdRules.StartingName`, which cuts the owner's name so "<name>'s household" fits the limit; `Household.Renamed` cleans through the same rule.
2. Only an owner renames: `RenameHousehold` answers `NotAnOwner` (the invitations' refusal, `owner-only`) to a member. The owner check comes before the name check, so a member learns nothing about names.
3. `IHouseholdRepository.RenameAsync` changes the name and nothing else, in the household the caller works in.
4. Several owners ([ADR 0135](../../../doc/decisions/0135-household-owners.md)). `MakeOwner` makes a member an owner and succeeds unchanged for an owner; `StepDown` makes the caller a member. Both check in order: the household exists (`NoSuchHousehold`), the caller is an owner (`NotAnOwner`), then `MakeOwner` that the account is a member (`NoSuchMember`) and `StepDown` that another owner remains (`LastOwner`). Nobody changes another owner's role.
5. `IHouseholdRepository.StepDownAsync` holds the last-owner rule under concurrency: one transaction locks the household's member rows, counts the other owners and only then changes the role. Do not replace it with a single `UPDATE`.
6. `IHouseholdRepository.IsMemberAsync` answers false for an account an admin has disabled, so every access check built on it (`ResolveCaller`, `ResolveAccessToken`, `CheckOAuthGrant`, the OAuth consent decision) refuses it, and enabling the account restores them. The household and its other members are unaffected.
7. `ResolveCaller` answers `NoSuchHousehold` first for a non-member, and only for a member of a household an instance admin has suspended answers `HouseholdSuspended` (problem `household-suspended`, 403; through an access token or OAuth connection the same refusal is the 401 of an invalid token). Every household-scoped request is resolved through it, so nothing else checks suspension for members.

## Where things are

`HouseholdHandlers`, `HouseholdsController` (`PUT /api/households/{householdId}`, as an eater is replaced with `PUT`; `PUT /api/households/{householdId}/owners/{accountId}` makes an owner and `DELETE /api/households/{householdId}/owners/me` steps down). Web app: `features/household/`. `HouseholdSection.vue` on `/account` shows the name to every member and a rename form to an owner, online only; `HouseholdMembers.vue` lists the members with their roles and gives an owner "Make owner" and "Step down", online only; `useHousehold.ts` holds the household it shows. Someone in more than one household also gets a "Switch household" select there; the household in use is chosen and kept on the device by `useHouseholdStore.ts` ([ADR 0068](../../../doc/decisions/0068-choosing-a-household.md)), and the server takes it from the path as before.
