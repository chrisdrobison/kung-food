# Problem types

The API refuses a request with an RFC 9457 problem details body, content type `application/problem+json`. `type` is one of the stable URNs below; `title` and `status` always go with it, and `detail` is a sentence a person can read. Clients branch on `type`, never on `title` or `detail`.

A test fails when `src/KungFood.Web` names a type that is not listed here, and when a refusal declared in `KungFood.Application` is not turned into a problem by the web project.

| Type | Status | Raised when |
|---|---|---|
| `urn:kungfood:problem:email-invalid` | 400 | The email is not an address. |
| `urn:kungfood:problem:display-name-missing` | 400 | The display name is empty once trimmed. |
| `urn:kungfood:problem:display-name-too-long` | 400 | The display name is over 100 characters. |
| `urn:kungfood:problem:email-taken` | 409 | An account already uses the email, whatever its case. |
| `urn:kungfood:problem:no-such-household` | 404 | No household has that id, or the signed-in account is not a member of it. The two cases are the same response. |
| `urn:kungfood:problem:eater-name-missing` | 400 | An eater's name is empty once trimmed. |
| `urn:kungfood:problem:eater-name-too-long` | 400 | An eater's name is over 100 characters. |
| `urn:kungfood:problem:no-such-eater` | 404 | The household has no eater with that id. Another household's eater is the same response. |
| `urn:kungfood:problem:eater-is-a-member` | 409 | The change would rename a member to something other than their display name, or remove a member from the eaters. |
| `urn:kungfood:problem:recipe-invalid` | 400 | A recipe part is missing, too long or not understood: no title, a blank ingredient or step, an unknown unit, a unit with no quantity, a quantity that is not a fraction of 0 or more over a denominator above 0, or a range (`quantityTo`) whose upper bound is below its lower bound or has no lower bound. An update also refuses a missing `version` (`version`), and an `id` that is not the recipe's own for that kind of part or is used twice in the request (`ingredientGroups[0].lines[1].id`). A step link is refused when its line is not one of the recipe, its `lineRef` names no line of the request, it names a line twice or not at all, or its span is outside the text, empty or overlaps another (`stepGroups[0].steps[1].links[0].lineId`). The body carries a `field` member that names the part, such as `title` or `ingredientGroups[0].lines[1].unit`. |
| `urn:kungfood:problem:recipe-search-too-long` | 400 | The search text (`q` of `GET .../recipes`) is longer than 200 characters once trimmed (`RecipeRules.SearchMaxLength`). Nothing is searched. A blank `q` is not refused: it lists every recipe. |
| `urn:kungfood:problem:recipe-changed` | 409 | An update to a recipe, or a restore of one of its versions, sent a `version` that is no longer the recipe's: someone else saved first. Nothing changed; read the recipe again and redo the edit. |
| `urn:kungfood:problem:no-such-recipe` | 404 | The household has no recipe with that id, whether reading, editing or deleting it. Another household's recipe is the same response, and so is a recipe that was already deleted. |
| `urn:kungfood:problem:no-such-recipe-version` | 404 | The recipe has no saved version with that number, for a comparison or a restore. A recipe saved before history was kept has none. |
| `urn:kungfood:problem:recipe-photo-invalid` | 400 | The file sent as a recipe's photo (`PUT .../recipes/{recipeId}/photo`, part `file`) is missing, empty, not a picture, damaged in its header, or a picture that is not a JPEG, PNG, WebP or HEIC one (a GIF or AVIF, say), judged from its bytes and not its name or declared type. Nothing is stored and the recipe's photo is unchanged. |
| `urn:kungfood:problem:recipe-photo-too-large` | 413 | The photo is larger than 15 MB (`RecipePhotoRules.MaxBytes`), the request body is larger than that plus a little for the multipart framing, or the picture declares more pixels or a longer edge than the image processor will decode. Nothing is stored. |
| `urn:kungfood:problem:no-such-recipe-photo` | 404 | The recipe has no photo to remove, or no photo that is ready with that variant to read. The variant must be one of the photo's `variants` as a token such as `640.avif`; any other text is the same response. A recipe that does not exist, or is another household's, is `no-such-recipe` instead. |
| `urn:kungfood:problem:import-url-invalid` | 400 | The address to import is missing, over 2048 characters, not absolute, not `http` or `https`, or carries a user name or password. Nothing is recorded. An address that is well formed but points somewhere the fetcher may not go is not refused here: the import is recorded and fails with the code `blockedAddress`. |
| `urn:kungfood:problem:import-text-invalid` | 400 | The pasted text to import is blank once trimmed or over 100,000 characters (`ImportRules.TextMaxLength`). Nothing is recorded or stored. |
| `urn:kungfood:problem:import-source-ambiguous` | 400 | A request to start an import gave both `url` and `text`. Nothing is recorded. A request that gives neither is `import-url-invalid`. |
| `urn:kungfood:problem:import-file-invalid` | 400 | The file to import (`POST .../imports/files`, part `file`) is missing, empty, or is not a PDF, a Word `.docx` file or a JPEG, PNG or HEIC photo, judged from its bytes and not its name or declared type. An old `.doc` file gets a detail that says to save it as `.docx` or PDF. Nothing is recorded or stored. |
| `urn:kungfood:problem:import-file-too-large` | 413 | The file to import is larger than 10 MB (`ImportRules.FileMaxBytes`), or the request body is larger than that plus a little for the multipart framing. Nothing is recorded or stored. |
| `urn:kungfood:problem:no-such-import-image` | 404 | The import has no kept picture to show: the page gave none, it is still being copied, it could not be copied, or the recipe was saved or the import discarded. Another household's import is the same response. |
| `urn:kungfood:problem:no-such-import` | 404 | The household has no import with that id, whether reading it, choosing recipes from it, discarding it or saving a recipe from it (`importId` of a new recipe). Another household's import is the same response. |
| `urn:kungfood:problem:import-has-no-draft` | 409 | A recipe was to be saved from an import that has no draft: it is still queued or fetched, or it failed. Nothing is saved. |
| `urn:kungfood:problem:import-already-saved` | 409 | A recipe was to be saved from an import that was already saved, or an import that was saved was to be discarded (delete its recipe instead), whether by this request losing a race or by an earlier one. Nothing is saved; the import's `recipeId` says which recipe it made. |
| `urn:kungfood:problem:import-needs-ai-review` | 409 | A recipe was to be saved from an import whose draft has parts a model filled in or ingredient lines a model read (`needsAiReview`), and the request did not say `aiReviewed: true`. Nothing is saved and the import stays drafted. |
| `urn:kungfood:problem:import-choice-invalid` | 400 | The recipes chosen from a document that holds several (`POST .../imports/{importId}/choices`) are none, one is given twice or one is not among the recipes found (`indexes` outside 0 to the number found minus one), or `whole` (import it all as one recipe) is sent together with indexes. Nothing is made. |
| `urn:kungfood:problem:import-has-no-choice` | 409 | A choice was sent for an import that is not waiting for one: it is being read, drafted, failed, saved, discarded or has had its recipe deleted. Nothing is made. |
| `urn:kungfood:problem:import-not-discardable` | 409 | `DELETE .../imports/{importId}` named an import that is being read, was already discarded or had its recipe deleted. A saved import is `import-already-saved` instead. Nothing changed. |
| `urn:kungfood:problem:owner-only` | 403 | A member who is not an owner of the household tried to create, list or revoke its invitations. |
| `urn:kungfood:problem:no-such-invitation` | 404 | The household has no open invitation with that id: it does not exist, was used, revoked or expired, or belongs to another household. |
| `urn:kungfood:problem:invitation-not-usable` | 404 | The token of an invitation to accept is unknown, expired, already used or revoked, or is not shaped like a token. All of these give this one response. |
| `urn:kungfood:problem:passkey-rejected` | 400 | The passkey could not be verified. A registration that is refused leaves no account or passkey behind. |
| `urn:kungfood:problem:sign-in-failed` | 401 | The passkey did not sign anyone in. |
| `urn:kungfood:problem:external-sign-in-not-configured` | 404 | A Google endpoint was called on a server with no Google client configured. `GET /api/auth/providers` says whether Google is available. |
| `urn:kungfood:problem:external-sign-in-failed` | 400 | A Google sign-in or link did not complete: the browser came back with a tampered or expired state, Google reported an error or the person declined, the answer failed validation, the short-lived cookie was missing, or Google gave no subject or no usable email. Nothing is created and nobody is signed in. |
| `urn:kungfood:problem:external-email-unverified` | 400 | Google would not vouch for the email of a new visitor. No account is created and no existing account is matched. |
| `urn:kungfood:problem:external-email-in-use` | 409 | A new visitor's verified Google email is already an account's email. Nothing is merged: the person signs in the way they did before and links Google from their account. |
| `urn:kungfood:problem:external-login-taken` | 409 | The Google identity is already linked to another account. |
| `urn:kungfood:problem:missing-request-header` | 400 | A write under `/api` did not send `X-KF-Request: 1`. |
| `urn:kungfood:problem:model-budget-spent` | 429 | The household has spent its model budget for the calendar month (UTC); the model was not asked. It starts again on the first of the next month. |
| `urn:kungfood:problem:model-unavailable` | 503 | No model provider is configured, or the provider could not be reached or would not answer. Features that do not need a model still work. |
| `urn:kungfood:problem:model-answer-not-usable` | 502 | The model answered but not in the shape the feature asked for. Nothing was kept; the call still counts against the budget. |

The five `external-` problems above are answered as JSON to a script. To a browser navigation (a request that accepts `text/html`) the Google routes redirect instead to `/sign-in?problem=<slug>`, or `/account?problem=<slug>` when linking, and the web app shows its own message for the slug ([ADR 0015](decisions/0015-google-sign-in.md), decision 13).

Other refusals, such as a body that does not parse, a path that does not exist or a method that is not allowed, carry the framework's own problem details and no `urn:kungfood:problem:` type. A request with no session answers 401 with a problem details body.
