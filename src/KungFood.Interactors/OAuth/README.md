# OAuth

The app as an OAuth authorization server for assistants that connect to `/mcp`. Decision: [ADR 0080](../../../doc/decisions/0080-oauth-authorization-server.md). OpenIddict, its endpoints and its stores are in `KungFood.Web/OAuth/` and `KungFood.DataSources.Postgres/OAuth/`; this slice holds only the decisions that are ours.

## Rules

1. A client is known only by its Client ID Metadata Document. `IClientMetadataSource` returns a `ClientMetadataOutcome`: a `ClientMetadataDocument` the Domain rules (`ClientIdUrl`, `ClientMetadataRules`) accepted, or a failure. A handler never sees a document those rules refused, and the source never caches an error.
2. `DecideOAuthConsent` is the whole of "may this member allow this": it refetches the document, matches the redirect with `RedirectUriRules.Matches`, checks membership of the household with `IsMemberAsync` and the permissions with `AccessTokenRules.IsDefined`, and answers the scopes `OAuthScopes.GrantedFor` gives. A denial needs none of that. The web transport turns the answer into a signed cookie; it decides nothing.
3. `CheckOAuthGrant` is asked by the token endpoint on every token request, so a member who left a household ends the grant. `FindOAuthSigningKey` and `KeepOAuthSigningKey` are the web host's way to its own signing key (sealed there; the port never opens it). These four messages carry no `Caller` and are allow-listed in `HouseholdScopeAllowList`.
4. A scope maps to one permission of an access token (`OAuthScopes`). A new permission is a new scope there and a new entry in the consent page's list (`features/mcp/connectClaudeText.ts`), and nothing else.
5. A refusal of our own endpoint (the consent API) is a problem in `Problems.cs`; a refusal of an OAuth endpoint is the OAuth error format and is not listed there.

## Where things are

`OAuthConsentController` (`/api/oauth/consent`), `OAuthAuthorizationController` (`/oauth/authorize`) and `OAuthTokenController` (`/oauth/token`) in `KungFood.Web/Controllers/`. `KungFood.Web/OAuth/` holds the OpenIddict wiring (`OAuthHosting`), `ClientIntake` (the event handler that makes an application row from the document), `ClientRegistration`, the consent cookie (`OAuthConsentTickets`), the signing key (`OAuthSigningKeyOptions`) and the pruning service. Web app: `features/oauth/` (`ConsentForm.vue`, on the route `/consent`).
