# KungFood.DataSources.Models.Anthropic

Builds an `IChatClient` from the official `Anthropic` SDK and registers it with `AddKungFoodAnthropicModels`. It registers nothing without `Models:Anthropic:ApiKey`. SDK retries are off (`MaxRetries = 0`).

See the configuration guide in [`KungFood.DataSources.Models`](../KungFood.DataSources.Models/README.md).
