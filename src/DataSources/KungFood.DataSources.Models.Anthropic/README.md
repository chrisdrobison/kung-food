# KungFood.DataSources.Models.Anthropic

Builds an `IChatClient` from the official `Anthropic` SDK and registers it with `AddKungFoodAnthropicModels`. It registers nothing without `Models:Anthropic:ApiKey`. SDK retries are off (`MaxRetries = 0`).

`AddKungFoodHouseholdAnthropicModels` registers, keyed by the provider, the client for a household's own key and the fault of a failed call ([ADR 0199](../../../doc/decisions/0199-asking-with-a-households-own-key.md)). It names the base address, so `ANTHROPIC_BASE_URL` does not apply. Of the server's `ANTHROPIC_CUSTOM_HEADERS` only an `anthropic-version` reaches a household's call; one the SDK sets itself, such as `Authorization` or `Content-Type`, makes the SDK fail before it sends, so households' Anthropic calls are unavailable there. After an SDK upgrade, check that `KeepOwnHeadersHandler` still keeps every header a call needs.

See the configuration guide in [`KungFood.DataSources.Models`](../KungFood.DataSources.Models/README.md).
