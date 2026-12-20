# 0014: Invitations are single-use hashed tokens, accepted through a narrow row-level policy

Date: 2026-12-07. Status: accepted.

## Context

Issue 47: an owner invites someone to a household with a link that expires, and a signed-in person who accepts it becomes a member. Accepting is the one household action made by someone who is not yet a member, so it cannot carry a `Caller` ([ADR 0007](0007-household-scoping.md)), and the invitation table has a `HouseholdId`, so it needs a forced row-level security policy ([ADR 0013](0013-row-level-security.md)). A token is a bearer secret: whoever holds it can join.

## Decision

1. **Own slice.** Invitations have their own messages, handler, port, table and glossary term. They touch households only by adding a member row.
2. **Token.** 32 bytes from `RandomNumberGenerator`, base64url without padding: 43 characters, 256 bits. It is returned once, in the response that creates the invitation, and never stored or logged. The table keeps its SHA-256 (`bytea`, unique index). A fast hash is enough for a token with this much entropy, which cannot be guessed or looked up in a table. Text that is not 43 URL-safe characters is refused before the database is asked.
3. **Lifetime.** Seven days, `InvitationRules.Lifetime`. The plans name none. An owner can revoke at any time.
4. **Owners only.** Creating, listing and revoking need the caller to be an owner of the household. The interactor decides it from the household's members (`NotAnOwner`, 403 `owner-only`), not the controller and not a new policy. The `HouseholdMember` policy still gives the caller; a role is a domain fact the policy has no need to know. A person who is not a member never learns the household exists (the policy's 404).
5. **One refusal for four causes.** An unknown, expired, already used or revoked token is `InvitationNotUsable`, 404 `invitation-not-usable`, with the same status, title and detail, so a token cannot be probed for what became of it. Time is `TimeProvider`.
6. **Already a member.** Accepting answers 200 with the household, keeps the role (an owner is never demoted) and leaves the invitation open. A double click or a retry therefore succeeds, and the link has not been spent on someone who was already inside.
7. **Single use under concurrency.** `AcceptAsync` runs in one transaction. It finds the open invitation by hash, switches to that household's scope, checks membership, then claims the invitation with `UPDATE ... WHERE Id = x AND UsedAt IS NULL AND RevokedAt IS NULL AND ExpiresAt > now` and adds the member only if one row changed. A second transaction waits on the row lock, re-evaluates the condition after the first commits and changes nothing, so it is refused. The integration tests race eight accounts for one token.
8. **Row-level security.** `Invitations` has a forced `household_isolation` policy like the other household tables, plus `find_by_token_hash`: `SELECT` only, `USING ("TokenHash" = kungfood_invitation_token_hash())`, where the function reads the transaction-local setting `kungfood.invitation_token_hash` (hex of the hash). It is set only inside `AcceptAsync`, as `kungfood.account_id` is for listing households. The setting finds one row and permits nothing else: the claim and the member insert run after `kungfood.household_id` is set to the invitation's household, under the ordinary policies. A test shows that with the hash alone the application role sees one row, updates and deletes none, and cannot insert a member. The application role has no bypass and there is no `SECURITY DEFINER` function.
9. **Exemptions** in the architecture allow-list: the message `AcceptInvitation` (the account is not a member yet; the token names the household) and the port method `IInvitationRepository.AcceptAsync` (it finds the household from the token hash). Create, list and revoke are scoped like every other slice.
10. **Endpoints.** The household routes use the `HouseholdMember` policy. `POST /api/invitations/accept` uses `SignedIn` and takes the token in the body, so it is not written to access logs or browser history as part of a URL.

## Costs accepted

1. There is no rate limit on accepting. A 256-bit token cannot be guessed, so a limit is defence in depth for a later change.
2. A valid token is a bearer credential. Anyone who sees it before the intended person can use it. An owner revokes it from the list.
3. Used and revoked rows are kept, with who used them and when, so the table grows; a later job may prune expired rows.
4. Accepting makes four statements in one transaction, and holds a row lock briefly.

## Not chosen

1. **Storing the token, or encrypting it.** A database leak would hand out working invitations.
2. **A slow hash (bcrypt, Argon2).** It protects low-entropy secrets; this one is random.
3. **A `SECURITY DEFINER` function that accepts.** It needs a second, privileged role. The narrow policy works.
4. **Letting the application role bypass RLS for accepting.** That removes the protection for every table.
5. **A `Caller` made without membership for the joining account.** `Caller` is proof of membership ([ADR 0007](0007-household-scoping.md)); a fake one would end that.
6. **An authorization policy that checks the owner role.** The decision belongs in an interactor, and the policy would only repeat it.
7. **Refusing an account that already belongs.** A fifth distinct answer that tells a probing client more, and punishes a retry.

Added later: see [ADR 0140](0140-invitation-links-in-the-web-app.md) for the web app's links.
Added later: see [0141](0141-sign-up-mode.md).
