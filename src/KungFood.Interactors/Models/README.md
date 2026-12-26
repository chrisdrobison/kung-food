# Models

What a household spends on model calls, and its own model key.

## Rules

1. The model key commands and query are for owners. They refuse a household that is not there, then a member who is not an owner, then a key that cannot be kept.
2. What each provider takes is `HouseholdModelKey.TryMake` in Domain.
3. No answer to a member holds the key: the query and the save answer `SavedHouseholdModelKey`, which has no place for it ([ADR 0198](../../../doc/decisions/0198-household-model-keys-sealed-in-the-data-source.md)). Keep the opened `ModelKeySecret` out of messages, answers and logs, and never put `SaveHouseholdModelKey` on a queue: a queued message is stored with the key readable.
4. A key that does not open is `NeedsSavingAgain`, never an error.
