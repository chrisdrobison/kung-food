# KungFood.DataSources.Models.OpenAI

Builds an `IChatClient` from the `OpenAI` SDK. `AddKungFoodOpenAIModels` needs `Models:OpenAI:ApiKey`. `AddKungFoodOpenAICompatibleModels` needs `Models:OpenAICompatible:BaseAddress` (an absolute web address; OpenRouter, Ollama or any chat-completions server) and sends a placeholder key when none is set. Either registers nothing when its setting is missing. One chat client is kept per model id (`PerModelChatClient`). SDK retries are off.

See the configuration guide in [`KungFood.DataSources.Models`](../KungFood.DataSources.Models/README.md).
