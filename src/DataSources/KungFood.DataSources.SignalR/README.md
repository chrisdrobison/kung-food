# KungFood.DataSources.SignalR

The notices behind `IHouseholdNotices`: it tells a household's connected devices that something changed so they read it again ([ADR 0049](../../../doc/decisions/0049-live-shopping-list.md)).

## References

`Domain`, `Kitchen` and `Repositories` only, plus the ASP.NET Core shared framework for SignalR. It never references `Application` (`DependencyRules`).

## Rules

1. `SignalRHouseholdNotices` implements `IHouseholdNotices`. It is `internal sealed`, registered by `AddKungFoodSignalR`, sends `{entity, version}` as the client method `changed` to the group of the household, and logs and drops a failure: a notice never fails the change it follows.
2. `HouseholdHub` is `internal` and holds no logic and no method a client can call. On connect it joins the group named by the `householdId` in its route. Who may connect is the host's policy on the endpoint, not this library's (hard rule 16); `MapKungFoodLive` returns the endpoint builder for the host to add it.
3. The notice carries no data: the entity (`shopping-list`) and the version. WebSockets only; in-memory groups, one instance, no backplane.

## Where things go

`HouseholdHub.cs`, `SignalRHouseholdNotices.cs`, `LiveNotice.cs`, `SignalRServices.cs` (`AddKungFoodSignalR`) and `SignalREndpoints.cs` (`MapKungFoodLive`).

## Tests

`tests/KungFood.Web.Tests/LiveShoppingListOverTheApi.cs` connects a real SignalR client to the in-process host. The Specs record notices with `KungFood.Testing.InMemoryHouseholdNotices`.

```
dotnet test --project tests/KungFood.Web.Tests
```
