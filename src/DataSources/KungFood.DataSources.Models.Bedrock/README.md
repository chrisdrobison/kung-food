# KungFood.DataSources.Models.Bedrock

Builds an `IChatClient` for Amazon Bedrock (`AWS.Bedrock.MEAI`) and registers it with `AddKungFoodBedrockModels`. It registers nothing unless `Models:Bedrock:Region` is set.

## Rules

1. The client is built on first use (`DeferredChatClient`), so a machine with no AWS credentials starts the host. A failed lookup is thrown by the call, becomes "unavailable" in the gateway, and is tried again next time.
2. `Models:Bedrock:Profile` reads credentials from that profile of the shared AWS config instead of the default chain.
3. SDK retries are off (`MaxErrorRetry = 0`).

See the configuration guide in [`KungFood.DataSources.Models`](../KungFood.DataSources.Models/README.md).
