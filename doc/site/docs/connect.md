---
title: Connect Claude or ChatGPT
description: Let your own Claude, Claude Code or ChatGPT read your recipes and plan with you, through Kung Food's MCP server.
---

# Connect Claude or ChatGPT

Kung Food has an [MCP](https://modelcontextprotocol.io) server. Connect your own assistant to it and the assistant can search your recipes, read one at any scale, see your week and shopping list, and, if you allow it, change them.

The assistant is yours: Kung Food pays for nothing it does.

:::caution[Not tried with a real assistant yet]

The server is tested against a stand-in client. Nobody has yet connected Claude, Claude Code or ChatGPT itself. The steps below follow each assistant's own documentation; [open an issue](https://github.com/chrisdrobison/kung-food/issues) if one does not work.

:::

## Two ways in

| Way | For | How it signs in |
|---|---|---|
| **A connection** | Claude and ChatGPT | You add the server's address and sign in to Kung Food; nothing to copy. |
| **An access token** | Claude Code and other assistants that send a header | You make a token on **Account** and paste it into the assistant. |

Both lead to the same tools, with the same permissions.

The server's address is your site's address with `/mcp` on the end, such as `https://recipes.example.com/mcp`. **Account** shows it under **Connections**.

## Connect Claude

Claude connects from Anthropic's cloud, so your site must be [reachable from the internet](./self-hosting/proxy.md#assistants-need-a-public-address).

1. In Claude, open the connectors settings, choose **Add custom connector**, and paste the address.
2. Choose OAuth as the sign-in method, if asked, and add it.
3. Choose **Connect**. Kung Food opens and asks you to sign in.
4. Kung Food shows "claude.ai wants to connect". Pick the **Household** and tick **What it may do**, then **Allow**.

Claude's own steps, and which plans have custom connectors, are in [Getting started with custom connectors](https://support.claude.com/en/articles/11175166-getting-started-with-custom-connectors-using-remote-mcp).

## Connect ChatGPT

ChatGPT connects from OpenAI's cloud too, and custom MCP servers are for some plans only.

1. In ChatGPT, add a custom MCP server, and paste the address as its server URL.
2. Choose OAuth for authentication.
3. When Kung Food opens, sign in, pick the household and what it may do, then **Allow**.

OpenAI's own steps are in [Connecting custom MCP servers in ChatGPT](https://help.openai.com/en/articles/12584461-developer-mode-apps-and-full-mcp-connectors-in-chatgpt-beta). ChatGPT asks you before each tool that changes something.

## Connect Claude Code with a token

1. On **Account**, under **Connect Claude**, choose **Make a token**.
2. Name it, tick **What the token may do**, choose when it **Stops working** (90 days unless you choose otherwise), and make it.
3. Copy the token now: it is shown only once.
4. Copy the command shown beside it and run it. It looks like this:

```bash
claude mcp add --transport http kung-food https://recipes.example.com/mcp --header "Authorization: Bearer <token>"
```

Any other assistant that sends an `Authorization: Bearer` header to a Streamable HTTP MCP server works the same way. Each member can hold up to ten tokens.

## What it can do

Every connection and token can read. What it may change is what you ticked; that cannot be changed later, so make a new token or connect again to change it.

| Tool | What it does | Needs |
|---|---|---|
| `search_recipes` | Finds recipes by title, ingredients, notes, steps or tags, optionally in one cookbook. | nothing more |
| `get_recipe` | Reads a recipe at an exact scale, number of servings or units. | nothing more |
| `list_cookbooks` | Lists the household's cookbooks. | nothing more |
| `get_cookbook` | Reads a cookbook's recipes in its order. | nothing more |
| `get_planning_context` | Reads who eats, what they thought of recent meals, the pantry and the open days, to plan with. | nothing more |
| `get_week_plan` | Reads a week's meals and who eats them. | nothing more |
| `propose_week_plan` | Suggests meals for the empty days, the way the app does. Saves nothing. | nothing more |
| `validate_plan` | Checks meals for allergies, foods an eater avoids, time limits and recipes an eater refused. Saves nothing. | nothing more |
| `get_shopping_list` | Reads the shopping list. | nothing more |
| `update_shopping_list` | Adds, checks off and removes items. | **Change the shopping list** |
| `commit_week_plan` | Adds meals to a week. Never moves or removes one. | **Change the meal plan** |
| `save_recipe` | Makes a recipe from ingredient lines, or replaces one. Every save is a version you can restore. Never deletes. | **Add and change recipes** |
| `import_recipe` | Sends a web address or recipe text to Kung Food's import. You review and save the draft in the app; nothing is saved as a recipe until you do. | **Add and change recipes** |
| `log_cook` | Records that a recipe was cooked, with each eater's verdict. Never changes an entry. | **Log what you cook** |

The assistant is asked to check with you before it changes anything, but a connection or token with a permission can act without asking. Amounts come worked out by Kung Food; the assistant does no arithmetic on them.

## Stop it

- **A connection:** on **Account**, under **Connections**, open the menu beside it and choose **End connection**. It stops at once.
- **A token:** on **Account**, under **Connect Claude**, open the menu beside it and choose **Revoke**. It stops at once. A token that leaks can do what it allows until you do.

## For the person running the server

- Claude and ChatGPT are known by their addresses, `claude.ai` and `chatgpt.com`. To let another assistant connect through OAuth, add its host to [`ClientMetadata:ExtraHosts`](./configuration/reference.md#clientmetadata).
- Keep [`OAuth:KeySecret`](./configuration/reference.md#oauth) as it is. With another value the API refuses to start until you restore it or delete the one row of the `OAuthSigningKeys` table, which ends every connection. Tokens are not affected.
- The connection steps need the site's public origin set right; see [Put it behind HTTPS](./self-hosting/proxy.md).
