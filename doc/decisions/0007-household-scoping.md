# 0007: Household scoping is carried by the message and the port, and checked by architecture tests

Date: 2026-12-07. Status: accepted.

## Context

Hard rule 5 says every query and command is scoped to a household. A rule that each slice must remember is the kind that fails once, quietly, in a slice nobody was watching. Issue 44 asks that a household is attached to every command and query by the bus, that a message with no household is refused, and that the architecture tests fail on a message type with no scope. Postgres row-level security (issue 45) is the second line and is not part of this decision.

## Decision

1. **The scope is a value, `Caller`** (`KungFood.Domain/Households`): the account asking and the household it acts in. Its constructor refuses an empty id. A command or query that acts in a household implements `IHouseholdScoped` and carries the `Caller`, for example `GetHousehold(Caller Caller)`. The household never comes from a request body or route parameter that a handler trusts.
2. **A `Caller` is proof of membership.** Only `HouseholdHandlers` make one, from `ResolveCaller(AccountId, HouseholdId)`, which checks the account is a member and otherwise refuses with `NoSuchHousehold`. A household that does not exist and one the account is not in give the same refusal. A transport takes the account id from the session, sends `ResolveCaller` for the household the client names, and builds the household-scoped message from the result. The HTTP transport does this in one place, the `HouseholdMember` authorization policy (hard rule 16): its handler takes the account id from the session and the `householdId` route value, sends `ResolveCaller` through the bus and keeps the `Caller` for the action, and a refusal is answered with the same 404 `NoSuchHousehold` problem as before. The guarantee still lives in the message type and the interactor; the policy only obtains the `Caller`. An architecture test fails on an action with a `householdId` route parameter that lacks the policy, and on a controller that sends `ResolveCaller` itself. An architecture test fails if `new Caller(` appears in `src` outside `KungFood.Interactors/Households`.
3. **A port method takes `Guid householdId`** and treats another household's data as absent: a read answers null or empty, a write answers false. Handlers pass `caller.HouseholdId`.
4. **Exemptions are written down.** A message or port that works before a household exists or across households is listed, with a reason, in the architecture test's allow-list (`tests/KungFood.Architecture.Tests/HouseholdScopeAllowList.cs`), not marked in the code it exempts: the Accounts messages and `IAccountRepository`, `ResolveCaller`, `ListHouseholds` and `IHouseholdRepository.ForAccountAsync`, and from [ADR 0014](0014-invitations.md) `AcceptInvitation` and `IInvitationRepository.AcceptAsync`. Everything else is scoped by default.
5. **Architecture tests** (`HouseholdScopeRules`) read the handled messages from the Interactors assembly and the ports from the Repositories assembly. They fail on a message that neither implements `IHouseholdScoped` nor is listed, and on a port method that neither takes `householdId` nor is listed. They also fail on a listed entry with a blank reason or a stale one (a message that is scoped or no longer handled, a method that takes `householdId` or no longer exists). They check that the scan finds the handlers and ports, and that it flags a sample unscoped message and port method.
6. **A household is created when an account is registered**, in the same transaction as the account and its passkey (`IAccountRepository.RegisterAsync` takes the `Household`). The account is its owner. Registration is the first sign-in; later sign-in methods create accounts through the same message, so they start a household the same way. Accounts that existed before the `Households` migration are given one by the migration.

## Why not Wolverine middleware

The issue speaks of bus middleware that attaches the household. Wolverine middleware can stop a handler but cannot return a FluentResults refusal to `InvokeAsync`, so a refusal would reach the controller as a null result or an exception. Attaching the household in the pipeline would also hide it from the message type, so a spec could not send a household message without faking the pipeline and the architecture test could not see which messages are scoped. A message that must carry a `Caller`, which only the membership check can create, gives the same guarantee in the type system. Middleware can still be added later for cross-cutting work that does not return refusals.

## Costs accepted

1. A household-scoped message carries a `Caller`, so a request makes two bus calls, `ResolveCaller` and then the message. Over HTTP the first is made by the `HouseholdMember` policy, not by each controller action.
2. The household id a client names is verified once per request. A background job or MCP tool call resolves its `Caller` the same way.
3. There is no default household: a request names the household it acts in. Choosing one for a session is a later decision.

## Not chosen

1. Wolverine middleware that reads the caller from the message envelope: see above.
2. A scoped `ICurrentHousehold` service read by repositories: it is invisible in a message or port signature, so nothing can check that a method uses it, and a job outside a request has none.
3. An EF Core global query filter: it would scope Postgres queries only and hide the scope from the port, and row-level security (issue 45) already covers the database.
4. An authorization policy as the only check: it guards HTTP only, and MCP tool calls and background jobs need the same check; it sits on the action, so the architecture test could not prove that each message is scoped; and it would put the membership rule in the transport. The policy is kept as the HTTP way of obtaining a `Caller`, not as the guarantee.
