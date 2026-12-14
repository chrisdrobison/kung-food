# Households

The tenant every other slice belongs to, and who may change it. Members join by invitation (see Invitations); a new account starts a household it owns.

## Rules

1. A household's name is cleaned and checked by `HouseholdRules` (Domain, pure): trimmed, not empty, at most `NameMaxLength` (100) characters, the same limit as an eater's and an account's display name. `Household.StartedBy` names a household through `HouseholdRules.StartingName`, which cuts the owner's name so "<name>'s household" fits the limit; `Household.Renamed` cleans through the same rule.
2. Only an owner renames: `RenameHousehold` answers `NotAnOwner` (the invitations' refusal, `owner-only`) to a member. The owner check comes before the name check, so a member learns nothing about names.
3. `IHouseholdRepository.RenameAsync` changes the name and nothing else, in the household the caller works in.

## Where things are

`HouseholdHandlers`, `HouseholdsController` (`PUT /api/households/{householdId}`, as an eater is replaced with `PUT`). Web app: `features/household/`. `HouseholdSection.vue` on `/account` shows the name to every member and a rename form to an owner, online only; `useHousehold.ts` holds the household it shows. Someone in more than one household also gets a "Switch household" select there; the household in use is chosen and kept on the device by `useHouseholdStore.ts` ([ADR 0068](../../../doc/decisions/0068-choosing-a-household.md)), and the server takes it from the path as before.
