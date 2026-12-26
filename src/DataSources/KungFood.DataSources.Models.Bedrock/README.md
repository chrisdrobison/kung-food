# KungFood.DataSources.Models.Bedrock

Builds an `IChatClient` for Amazon Bedrock (`AWS.Bedrock.MEAI`) and registers it with `AddKungFoodBedrockModels`. It registers nothing unless `Models:Bedrock:Region` is set.

## Rules

1. The client is built on first use (`DeferredChatClient`), so a machine with no AWS credentials starts the host. A failed lookup is thrown by the call, becomes "unavailable" in the gateway, and is tried again next time.
2. `Models:Bedrock:Profile` reads credentials from that profile of the shared AWS config instead of the default chain.
3. SDK retries are off (`MaxErrorRetry = 0`).
4. `AddKungFoodHouseholdBedrockModels` registers, keyed by the provider, the client for a household's own Bedrock API key and the fault of a failed call ([ADR 0199](../../../doc/decisions/0199-asking-with-a-households-own-key.md)). It sends that key as a bearer token (`AuthSchemePreference`, without which none is sent) and uses no AWS credentials or endpoint setting of the server.

See the configuration guide in [`KungFood.DataSources.Models`](../KungFood.DataSources.Models/README.md).
