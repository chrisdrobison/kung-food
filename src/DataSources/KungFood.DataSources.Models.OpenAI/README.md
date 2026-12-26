# KungFood.DataSources.Models.OpenAI

Builds an `IChatClient` from the `OpenAI` SDK. `AddKungFoodOpenAIModels` needs `Models:OpenAI:ApiKey`. `AddKungFoodOpenAICompatibleModels` needs `Models:OpenAICompatible:BaseAddress` (an absolute web address; OpenRouter, Ollama or any chat-completions server) and sends a placeholder key when none is set. Either registers nothing when its setting is missing. One chat client is kept per model id (`PerModelChatClient`). SDK retries are off.

`AddKungFoodHouseholdOpenAIModels` registers, keyed by both providers, the client for a household's own key and the fault of a failed call ([ADR 0199](../../../doc/decisions/0199-asking-with-a-households-own-key.md)). A compatible service's address is reached only through `IPublicWeb`.

See the configuration guide in [`KungFood.DataSources.Models`](../KungFood.DataSources.Models/README.md).
