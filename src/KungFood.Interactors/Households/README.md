# Households

The tenant every other slice belongs to, and who may change it. Members join by invitation (see Invitations); a new account starts a household it owns.

## Rules

1. A household's name is cleaned and checked by `HouseholdRules` (Domain, pure): trimmed, not empty, at most `NameMaxLength` (100) characters, the same limit as an eater's and an account's display name. `Household.StartedBy` names a household before any limit applies; `Household.Renamed` cleans through the same rule.
2. Only an owner renames: `RenameHousehold` answers `NotAnOwner` (the invitations' refusal, `owner-only`) to a member. The owner check comes before the name check, so a member learns nothing about names.
3. `IHouseholdRepository.RenameAsync` changes the name and nothing else, in the household the caller works in.

## Where things are

`HouseholdHandlers`, `HouseholdsController` (`PUT /api/households/{householdId}`, as an eater is replaced with `PUT`). Web app: `features/household/`. `HouseholdSection.vue` on `/account` shows the name to every member and a rename form to an owner, online only; `useHousehold.ts` holds the household it shows.
