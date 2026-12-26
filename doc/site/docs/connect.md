---
title: Connect Claude or ChatGPT
description: Let your own Claude, Claude Code or ChatGPT read your recipes and plan with you, through Kung Food's MCP server.
---

# Connect Claude or ChatGPT

Kung Food includes an [MCP](https://modelcontextprotocol.io) server. A connected assistant can search recipes, read them at any scale, view the week plan and shopping list, and, with permission, change them.

Assistant usage is billed to your own Claude or ChatGPT account, not to the server.

:::caution[Untested with real assistants]

The MCP server is tested against a test client, not yet against Claude, Claude Code or ChatGPT. The steps below follow each vendor's documentation; [open an issue](https://github.com/chrisdrobison/kung-food/issues) if something doesn't work.

:::

## Authentication

| Method | For | How |
|---|---|---|
| **OAuth connection** | Claude and ChatGPT | Add the server URL in the assistant and sign in to Kung Food. |
| **Access token** | Claude Code and other clients that send a bearer token | Create a token on **Account** and give it to the client. |

Both expose the same tools and permissions.

The MCP endpoint is your site's origin plus `/mcp`, such as `https://recipes.example.com/mcp`. It is also shown on **Account** under **Connected apps**.

## Connect Claude

Claude connects from Anthropic's infrastructure, so your site must be [reachable from the internet](./self-hosting/proxy.md#public-access-for-assistants).

1. On the web, open [claude.ai/customize/connectors](https://claude.ai/customize/connectors), choose **Add** → **Add custom connector**, and paste the MCP URL.
2. Choose OAuth if asked, and add it.
3. Choose **Connect** and sign in to Kung Food.
4. On the consent screen, pick the **Household**, select permissions under **What it may do**, and choose **Allow**.

A custom connector doesn't have to be listed in Claude's connector directory or reviewed by Anthropic. For Claude's steps and plan availability, see [Get started with custom connectors](https://support.claude.com/en/articles/11175166-get-started-with-custom-connectors-using-remote-mcp).

### Mobile app

The connector belongs to your Claude account. After you add it on the web, it appears in the iOS and Android apps the next time you log in. To use it in a chat, tap **+** and turn on Kung Food under **Connectors**.

## Connect ChatGPT

ChatGPT also needs a publicly reachable site, and custom MCP servers are limited to some plans.

1. In ChatGPT, add a custom MCP server with the MCP URL.
2. Choose OAuth for authentication.
3. Sign in to Kung Food, pick the household and permissions, and choose **Allow**.

For OpenAI's steps, see [Connecting custom MCP servers in ChatGPT](https://help.openai.com/en/articles/12584461-developer-mode-apps-and-full-mcp-connectors-in-chatgpt-beta). ChatGPT asks for confirmation before each tool call that changes data.

## Connect Claude Code with a token

1. On **Account**, open **Connected apps**, choose **Use a token instead**, then **Make a token**.
2. Name it, select permissions, and set an expiry (default 90 days).
3. Copy the token; it is shown until you leave the page.
4. Run the command shown beside it:

```bash
claude mcp add --transport http kung-food https://recipes.example.com/mcp --header "Authorization: Bearer <token>"
```

Any client that supports Streamable HTTP with an `Authorization: Bearer` header works the same way. Each member can have up to ten tokens.

## Tools

Every connection and token has read access. Write permissions are fixed when the token or connection is created; to change them, create a new one.

| Tool | Description | Permission |
|---|---|---|
| `search_recipes` | Finds recipes by title, ingredients, notes, steps or tags, optionally in one cookbook. | — |
| `get_recipe` | Reads a recipe at an exact scale, number of servings or units. | — |
| `list_cookbooks` | Lists the household's cookbooks. | — |
| `get_cookbook` | Reads a cookbook's recipes in its order. | — |
| `get_planning_context` | Reads who eats, what they thought of recent meals, the pantry and the open days, to plan with. | — |
| `get_week_plan` | Reads a week's meals and who eats them. | — |
| `propose_week_plan` | Suggests meals for the empty days, the way the app does. Saves nothing. | — |
| `validate_week_plan` | Checks meals for allergies, foods an eater avoids, time limits and recipes an eater refused. Saves nothing. | — |
| `get_shopping_list` | Reads the shopping list. | — |
| `update_shopping_list` | Adds, checks off and removes items. | **Change the shopping list** |
| `commit_week_plan` | Adds meals to a week. Never moves or removes one. | **Change the meal plan** |
| `save_recipe` | Makes a recipe from ingredient lines, or replaces one. Every save is a version you can restore. Never deletes. | **Add and change recipes** |
| `set_recipe_tags` | Changes only a recipe's tags. Every change is a version you can restore. | **Add and change recipes** |
| `import_recipe` | Sends a web address or recipe text to Kung Food's import. You review and save the draft in the app; nothing is saved as a recipe until you do. | **Add and change recipes** |
| `log_cook` | Records that a recipe was cooked, with each eater's verdict. Never changes an entry. | **Log what you cook** |

The server instructs assistants to confirm before changing anything, but a connection or token with write permission can act without asking. Quantities are computed by Kung Food; the assistant does no arithmetic on them.

## Revoking access

- **Connection:** **Account** → **Connected apps** → **End**.
- **Token:** **Account** → **Connected apps** → **Revoke**.

Both take effect immediately.

## Server configuration

- Claude and ChatGPT are allowed by host (`claude.ai`, `chatgpt.com`). To allow another OAuth client, add its host to [`ClientMetadata:ExtraHosts`](./configuration/reference.md#clientmetadata).
- Don't change [`OAuth:KeySecret`](./configuration/reference.md#oauth). With a different value the API won't start until you restore it or delete the row in `OAuthSigningKeys`, which ends every OAuth connection. Access tokens are unaffected.
- OAuth requires the public origin to be set correctly; see [Put it behind HTTPS](./self-hosting/proxy.md).
