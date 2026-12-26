# KungFood.DataSources.Models

The one `IModelGateway` ([ADR 0023](../../../doc/decisions/0023-model-gateway.md)), built over `Microsoft.Extensions.AI`'s `IChatClient`. It holds routing, the schema request, strict checking of the answer, usage and the "unavailable" mapping. It holds no vendor SDK; the provider libraries next to it register an `IChatClient`.

## References

`Domain`, `Repositories`. Never `Application` or `Interactors`, and never a sibling model library.

## Rules

1. A provider failure of any kind, or no provider, is `ModelOutcome.Unavailable`, never an exception. The caller's own cancellation is rethrown.
2. One call, no retry. A non-conforming answer is an error that still reports its tokens.
3. A route with no model or no price is unavailable, so a call is never free by mistake.
4. Starting the host reads no credentials and makes no call.
5. `AskWithHouseholdKeyAsync` asks a household's own provider ([ADR 0199](../../../doc/decisions/0199-asking-with-a-households-own-key.md)): it works with `Provider` `None`, uses the built-in route for Anthropic and Bedrock whatever `Routing` says, and the named model at a price of zero for the others. It builds the client from the keyed factory the provider library registered. A failure of the key is `ModelOutcome.KeyNotUsable`; only the exception's type is logged.

## Configuration

Section `Models` (environment variables use `__`, for example `Models__Provider`).

| Key | Meaning |
|---|---|
| `Provider` | `Bedrock`, `Anthropic`, `OpenAI`, `OpenAICompatible`, or `None` (also unset). |
| `MonthlyCapUsd` | Dollars per household per calendar month (UTC). Default `1.00`. The starting value: a default saved on the admin Limits page wins, then a household's own budget ([ADR 0145](../../../doc/decisions/0145-admin-households-and-model-budgets.md)). |
| `MaxOutputTokens` | Default `4096`. |
| `RequestTimeout` | Default `00:01:30`. |
| `Routing:<Capability>:<Provider>:Model`, `InputPerMillionUsd`, `OutputPerMillionUsd` | The model and its prices. Replaces the built-in route as a whole. |

Capabilities: `ExtractRecipe` (the page text, for the parts a page's recipe data lacks) and `ReadIngredientLines` (the lines the parser was unsure of); both are used by an import ([ADR 0025](../../../doc/decisions/0025-model-fallback-for-imports.md)). `ReadWeekWishes` reads a member's words for a week into preferences for the Suggest sheet, at the same built-in route as the import jobs ([ADR 0078](../../../doc/decisions/0078-wishes-for-the-week.md)). `SuggestCookbookSections` sorts a cookbook's recipes in no section into sections for the member to accept, at the same built-in route ([ADR 0102](../../../doc/decisions/0102-suggested-sections.md)). `SuggestCookbookTags` suggests tags for a cookbook's recipes for the member to accept, at the same built-in route ([ADR 0105](../../../doc/decisions/0105-suggested-tags.md)). `SuggestSubstitutes` suggests foods on hand for the foods a recipe has to buy, as text only, at the same built-in route ([ADR 0113](../../../doc/decisions/0113-a-models-substitute-suggestion.md)). `ReadPantryPhoto` names the foods in one to three photos of a shelf, at the same built-in route and with the same attachments ([ADR 0082](../../../doc/decisions/0082-pantry-from-a-photo.md)). `ReadReceipt` names the foods on one to three photos of a shop receipt, at the same built-in route and with the same attachments ([ADR 0143](../../../doc/decisions/0143-receipt-photo-into-the-pantry.md)). `ReadRecipeFromImage` reads a scanned PDF, a photo or the pictures of a Word file, and is the one capability called with attachments (`AskAsync` with `ModelAttachment`s: `application/pdf`, `image/jpeg`, `image/png` only; a PDF is never sent to an OpenAI-compatible service) ([ADR 0031](../../../doc/decisions/0031-reading-scans-and-photos-with-a-model.md)).

Built-in routes: each capability, `ReadRecipeFromImage` included, on Bedrock (`global.anthropic.claude-haiku-5-5`) and Anthropic (`claude-haiku-5-5`), $0.10 input and $0.50 output per million tokens. Check them against the provider's current price list. OpenAI and OpenAI-compatible have none; configure one per capability, for example:

```
Models__Routing__ExtractRecipe__OpenAICompatible__Model=some/model-id
Models__Routing__ExtractRecipe__OpenAICompatible__InputPerMillionUsd=0.15
Models__Routing__ExtractRecipe__OpenAICompatible__OutputPerMillionUsd=0.60
```

Do the same with `ReadIngredientLines` in place of `ExtractRecipe` for the second job; with one route missing, that job is unavailable and its lines stay as the parser left them.

## How to configure each provider

The web host wires only the provider `Models:Provider` names for the server's own calls, and the household factories of every provider. Secrets are AppHost parameters, declared only when set (`Parameters:models-<name>-api-key`, user secrets or environment).

1. **Bedrock** (development default): `Models:Provider=Bedrock`, `Models:Bedrock:Region` (default `us-east-1` in the AppHost). Credentials come from the AWS default chain on first use. The AppHost gives the API stand-in `AWS_ACCESS_KEY_ID` and `AWS_SECRET_ACCESS_KEY` for the S3 emulator and they shadow your own, so the AppHost names a profile, `default` unless `Models:Bedrock:Profile` says otherwise. The model needs access enabled in the Bedrock console.
2. **Anthropic**: `Models:Provider=Anthropic`, key in `Parameters:models-anthropic-api-key` (`Models:Anthropic:ApiKey`).
3. **OpenAI**: `Models:Provider=OpenAI`, key in `Parameters:models-openai-api-key` (`Models:OpenAI:ApiKey`), and a route.
4. **OpenRouter**: `Models:Provider=OpenAICompatible`, `Models:OpenAICompatible:BaseAddress=https://openrouter.ai/api/v1`, key in `Parameters:models-openai-compatible-api-key`, and a route with an OpenRouter model id.
5. **Ollama**: `Models:Provider=OpenAICompatible`, `Models:OpenAICompatible:BaseAddress=http://localhost:11434/v1`, no key, and a route with the local model name and prices of `0`. Use a model that supports structured output.

## Where things go

`ChatClientModelGateway.cs` (the gateway), `ModelsOptions.cs`, `ModelRouting.cs`, `ModelRoute.cs`, `ModelProvider.cs`, and `ModelsServices.cs` (`AddKungFoodModels`). Tests: [`KungFood.Models.Tests`](../../../tests/KungFood.Models.Tests/README.md).
