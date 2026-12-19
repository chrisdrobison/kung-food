# 0135: A household has several owners, and each steps down only themselves

Date: 2026-12-19. Status: accepted.

## Context

Issue 466. A household began with one owner for good. Handing a household over, or sharing the work of inviting and renaming, needed a way to make a member an owner and to step down.

## Decision

1. **Several owners.** An owner makes a member an owner (`MakeOwner`, idempotent) and steps themselves down (`StepDown`). Both are decided in the households interactor, as invitations decide `NotAnOwner` ([ADR 0014](0014-invitations.md)); the policy is still `HouseholdMember`.
2. **No demoting another owner.** An owner can only step themselves down. The common case is a handover, and nobody can take a household from a co-owner, so there is no ownership fight to settle.
3. **The last owner cannot step down** (`last-owner`, 409). `StepDownAsync` runs in one transaction: it locks the household's member rows in a fixed order (`SELECT ... FOR UPDATE`), counts the owners other than the caller, and changes the role only if one remains. A bare `UPDATE ... WHERE EXISTS` would let two owners on different rows both pass under READ COMMITTED.
4. **An account that is not a member cannot be made an owner** (`no-such-member`, 404).
5. **Roles are read on load.** Every member sees the roles when `/account` loads; a change is not pushed to other open pages.

## Costs accepted

1. An owner who wants a co-owner out of the role must ask them to step down.
2. Another member's open page shows old roles until it reloads; a refused action reloads the household.
