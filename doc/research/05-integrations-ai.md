# 05 - External integrations and AI (research, as of 2026-12-06)

Legend: **[V]** = verified on an official/primary page fetched during this research. **[U]** = unverified (secondary source, single anecdote, or from prior knowledge). Prices change often; re-check before committing.

---

## 1. Remote MCP server consumed by users' own Claude / ChatGPT

### 1.1 Transport
- Both Claude and ChatGPT want a **public HTTPS Streamable HTTP** endpoint (conventionally `/mcp`). ChatGPT docs: stable public HTTPS, no temporary tunnels for submission [V] https://developers.openai.com/apps-sdk/build/mcp-server . ChatGPT developer-mode docs also list SSE as accepted [U-secondary]. Claude: remote server over `https://` only for directory [V] https://claude.com/docs/connectors/building/submission
- ASP.NET Core: use the official C# MCP SDK (`ModelContextProtocol.AspNetCore`, `WithHttpTransport()`), stateless mode recommended behind a load balancer [U - from prior knowledge, check package version].
- Claude calls from `160.79.104.0/21`; a WAF in front of the auth server can break the flow [V] https://claude.com/docs/connectors/building/authentication

### 1.2 OAuth requirements (Claude) [V] https://claude.com/docs/connectors/building/authentication
- Unauthenticated request must return **HTTP 401** with `WWW-Authenticate: Bearer resource_metadata="https://.../.well-known/oauth-protected-resource"`. Claude ignores that header on a 200. Fallback: probes `/.well-known/oauth-protected-resource/<path>` then root.
- PRM `resource` must exactly equal the URL the user typed (including path). Claude uses only the **first** entry of `authorization_servers`.
- Auth server must serve RFC 8414 or OIDC discovery; must support PKCE S256 and advertise `code_challenge_methods_supported: ["S256"]`.
- Client identity: **CIMD supported by default** (used only if AS metadata advertises `client_id_metadata_document_supported: true` AND `"none"` in `token_endpoint_auth_methods_supported`), otherwise **DCR** fallback; or Anthropic-held static client (directory listings). DCR creates a new client per fresh connection, so prefer CIMD for scale.
- Redirect URI for claude.ai web/desktop/mobile/Cowork: `https://claude.ai/api/mcp/auth_callback`. Claude Code uses loopback (`http://localhost/callback`, `http://127.0.0.1/callback`, port ignored).
- `/token` must accept `application/x-www-form-urlencoded`; return `invalid_grant` for dead refresh tokens; rotate refresh tokens for public clients; `offline_access` appended if advertised. Discovery/registration/token endpoints must answer within 10 s (refresh 30 s).
- No `client_credentials` grant. Static header credentials (API key) are allowed for custom connectors on all plans, never in URL.
- "Lazy authentication" lets some tools work unauthenticated and prompt sign-in only when needed [V] (linked page, not fetched in full).
- Same infrastructure serves web, desktop, mobile, Claude Code, Cowork - so one implementation covers all surfaces.

### 1.3 OAuth requirements (ChatGPT) [V] https://developers.openai.com/apps-sdk/build/auth
- PRM at `/.well-known/oauth-protected-resource` or via `WWW-Authenticate` on 401; `authorization_servers`, `scopes_supported`.
- AS metadata with `S256`; **CIMD preferred** (`client_id_metadata_document_supported`), DCR supported (one registration per server connection). ChatGPT sends RFC 8707 `resource` on authorize and token requests; bind into `aud`. Return RFC 9207 `iss` param in every authorization response (gives stable redirect URI). Need `offline_access`/refresh tokens to avoid re-auth [V help article]. No machine-to-machine grants.
- Per-tool `securitySchemes` (`noauth`/`oauth2` + scopes).
- Practical implication: **run one OAuth/OIDC authorization server for the app** (e.g. OpenIddict or Duende in .NET, or the app's own login) that supports CIMD + DCR + PKCE S256 + RFC 8707 resource indicators + RFC 9207 `iss`. Use the same account/session as the web app so the consent screen is "Allow Claude/ChatGPT to access household X".

### 1.4 Who can use it
- **Claude:** custom connectors on Free, Pro, Max, Team, Enterprise (Free is limited in number of connectors [U]); Team/Enterprise owner adds connector for org [V]. Works on web, desktop, mobile (connectors added on web are available on mobile) [V auth page says same infra].
- **ChatGPT:** per the OpenAI help center, Business and Enterprise/Edu can connect custom MCP servers with write actions; **Pro was described as read/fetch only; web only, not mobile** [V https://help.openai.com/en/articles/12584461-developer-mode-and-mcp-connectors]. Conflicting secondary reports say all eligible users can now add custom servers via chatgpt.com/plugins, and developer mode is no longer required [U]. Treat ChatGPT write access for Plus/Pro consumers as **uncertain - re-verify; this is the biggest risk to the "no built-in chatbot" strategy for ChatGPT users**. Safe path: get listed in the ChatGPT directory (published plugins/apps work for ordinary users) [V submission exists].

### 1.5 Tool annotations and results
- Claude directory requires every tool to have `title` and `readOnlyHint` or `destructiveHint` [V]. ChatGPT review checks `readOnlyHint`, `destructiveHint`, `openWorldHint`; justifications cannot override mismatches; tools that create/update/delete need `readOnlyHint: false` [V https://developers.openai.com/plugins/deploy/app-review.md].
- `structuredContent` (concise data model can reuse, stable IDs), `content` (text), `_meta` (hidden from model, for widgets) [V OpenAI]. Always return useful text for hosts without UI.
- Keep results minimal (no internal IDs beyond stable ones, no secrets) [V].

### 1.6 MCP Apps / interactive widgets - can we render a meal-plan or recipe card in chat? **Yes.**
- MCP Apps is an **official MCP extension** (announced 2026-01-26) developed jointly by Anthropic, OpenAI and MCP-UI [V https://blog.modelcontextprotocol.io/posts/2026-01-26-mcp-apps/ via search result]. Mechanism: `ui://` resource with MIME `text/html;profile=mcp-app`, tool `_meta.ui.resourceUri`, sandboxed iframe, JSON-RPC over postMessage (`ui/notifications/tool-result`, `tools/call`, `ui/message`, `ui/update-model-context`) [V OpenAI ChatGPT UI page: https://developers.openai.com/apps-sdk/build/chatgpt-ui ].
- **Claude** renders MCP Apps inline, side panel, full screen; app tools, entry points (Artifacts page / sidebar pin), embedded websites, downloads. Side panel/entry points/app tools are not available in all orgs; entry points + embedded sites only for **Verified** directory listings [V https://claude.com/docs/connectors/building/mcp-apps/getting-started.md]. Claude needs `_meta.ui.domain` = first 32 hex of SHA-256(server URL) + `.claudemcpcontent.com` [V]. User sees an "Allow once / Always allow" prompt for the first display [V].
- **ChatGPT** implements MCP Apps and adds optional `window.openai` extensions (modal, checkout, widgetState); display modes inline card, carousel, fullscreen, PiP; CSP must declare `connectDomains`/`resourceDomains`/`frameDomains`; `_meta.ui.domain` required [V]. Older `openai/outputTemplate` aliases still work [V]. Anecdote: UI not rendering in developer mode for one user [U].
- One codebase: `@modelcontextprotocol/ext-apps` SDK `registerAppTool/registerAppResource`, `App.connect()` autodetects host [V]. The widget is JS/HTML (bundle a small Preact/Svelte single-file HTML) served by the .NET MCP server as a resource. Python/Go SDKs have helpers; for C# you hand-write the resource and `_meta` (it is just JSON) [U].
- Good widget candidates: **this week's meal plan (7-day grid with swap buttons)**, **recipe card with scaling/servings**, **shopping list with check-off** (widget calls `tools/call` directly - no model round trip), **pantry-photo "confirm items" editor**. Widgets can call server tools directly, which makes confirm/edit UX cheap.
- Must degrade: text/markdown fallback in `content`.

### 1.7 Directory submission
- **Claude** (portal https://claude.ai/directory/manage) [V]: any paid plan can submit; HTTPS remote server; OAuth 2.0 if acting on user account; every tool has `title` + read/destructive hint; privacy policy URL, docs URL, support contact, icon; listing text limits (name 100, one-liner 200, description 2000); test every tool; 7 policy acknowledgments (incl. prompt injection, conversation data collection, financial transactions); MCP Apps need 3-5 PNG carousel screenshots (>=1000px wide, no prompt in image). Auto-scanned and listed as **Community** by default; **Verified** label for human review (needed for entry points/embedded sites, per-customer URLs). Local MCPB submissions no longer accepted. Listing review criteria page: https://claude.com/docs/connectors/building/review-criteria.md (not fetched).
  - Self-hosters: a self-hosted app has per-customer URLs -> **URL pattern** option only publishable with Verified label; users can still add it as a custom connector (no directory) [V].
- **ChatGPT** (apps now submitted as **plugins** via plugin portal) [V https://developers.openai.com/plugins/deploy/app-review.md, https://developers.openai.com/plugins/deploy/submission.md]: public HTTPS domain, no placeholder URLs; reviewer demo account without MFA; annotations accurate; CSP for UI; **identity verification** (individual or business) in OpenAI Platform dashboard; only one version in review; **server origin cannot change between versions**; EU-data-residency projects cannot submit MCP plugins; private use should use custom MCP connection instead. Production endpoint may use OpenAI-managed mTLS [secondary]. Screenshots, test prompts/responses, privacy policy URL required [secondary/V].
  - Implication for self-hosted/OSS deployment: directory listing only works for **one canonical hosted instance** (origin fixed). Self-hosters use custom connectors.

### 1.8 Gemini
- **Gemini CLI**: MCP client, stdio/SSE/Streamable HTTP, OAuth for remote [V https://geminicli.com/docs/tools/mcp-server/ via search]. Report that Google stopped serving Gemini CLI on free/Pro/Ultra tiers on 2026-06-18 in favor of Antigravity CLI [U - secondary only].
- Gemini Enterprise and Gemini API Interactions/remote MCP support exist; Google-managed remote MCP servers for Google Cloud [V via search]. **Consumer Gemini app: no official statement of arbitrary custom remote MCP connectors found [U]**. Plan: do not depend on Gemini; Streamable HTTP + OAuth will work with it if/when added.

### 1.9 Tool-surface design
- OpenAI: one tool per distinct action, focused over multi-mode, action-oriented names, explicit input/output schemas, server `instructions` with key guidance in first 512 chars, keep names/schemas backward compatible [V]. No hard tool-count limit stated [V].
- General guidance (prior knowledge, widely accepted [U]): 10-25 tools is comfortable; beyond ~30-40 selection accuracy degrades and each tool definition costs context tokens in the user's chat. Design for **user intents**, not CRUD endpoints. Recommended surface (about 15-18):
  - Read: `search_recipes`, `get_recipe`, `get_meal_plan`, `get_shopping_list`, `get_pantry`, `get_household_context` (diet, members, ratings summary, constraints), `list_cookbooks`.
  - Write (non-destructive): `save_recipe` (from structured JSON the model extracted - **the user's model does the parsing for free**), `import_recipe_url`, `propose_meal_plan` (returns candidates + score breakdown, does not commit), `commit_meal_plan`, `swap_meal`, `add_to_shopping_list`, `check_off_items`, `update_pantry` (batch), `rate_meal`, `mark_cooked`.
  - Destructive (annotated): `delete_*` kept minimal, or soft-delete only.
- Prefer batch arguments (arrays) over many single calls; return IDs + short summaries; paginate; cap result size.

### 1.10 Sampling / elicitation
- MCP spec: **sampling is deprecated as of protocol version 2026-07-28 (SEP-2577)**, still functional for >= 12 months [V via Go SDK docs search result https://modelcontextprotocol.io/docs/2026-07-28/learn/client-concepts]. Third-party matrix: only 2 of 24 documented clients support sampling; elicitation 13/24 [U secondary: developersdigest.tech].
- Neither Claude's nor OpenAI's docs fetched mention sampling for claude.ai/ChatGPT [V: absent from fetched OpenAI pages; claude connector pages not exhaustively checked]. **Assume no sampling, and do not design around it.** Elicitation: Claude Desktop/Code reported supported [U]; claude.ai/ChatGPT unknown - use widgets (MCP Apps) or plain "ask the user" via the model for confirmations instead.
- Consequence: any LLM work the server needs (when not driven by the user's chat model) needs its own key (section 2). But design so that when the user's chat model is driving, **the model does the extraction/ranking and the server only validates and stores** (structured inputs with JSON schemas).

---

## 2. Server-side model usage: keys, costs, discounts

### 2.1 Key strategies
| Option | Pros | Cons |
|---|---|---|
| Operator key (hosted SaaS) | zero friction | you eat cost; abuse risk; need quotas/rate limits |
| BYOK per household (encrypted at rest; Anthropic/OpenAI/Gemini/OpenRouter) | no cost for operator; fits self-hosting | friction; support burden; key leakage risk |
| Local Ollama / OpenAI-compatible endpoint | privacy, free | quality on vision/structured output varies; self-host only |
| "Chat-driven only" (MCP) | no keys at all | no scheduled jobs; ChatGPT write access uncertain |

Recommendation: single `IChatClient` abstraction (`Microsoft.Extensions.AI`) with providers Anthropic / OpenAI-compatible (covers OpenAI, OpenRouter, Ollama, Gemini's OpenAI-compat endpoint [U]) ; operator key default with per-household monthly budget cap, BYOK override stored with envelope encryption (ASP.NET Data Protection + KMS). Features degrade gracefully when no key: manual import, JSON-LD scraping, no photo recognition.

### 2.2 Current low-cost models and prices (USD per 1M tokens)
Anthropic [V https://platform.claude.com/docs/en/about-claude/pricing]:
- **Claude Haiku 5.5**: $0.10 in / $0.50 out for prompts <=100k tokens (>100k: $0.50/$2.50); cache read $0.01; 5m cache write $0.125; **batch $0.05/$0.25**.
- Claude Haiku 4.5: $1 / $5; cache read $0.10; batch $0.50/$2.50.
- Claude Sonnet 5.5: $2 / $10; cache read $0.10; batch $1/$5. (Sonnet 5 stays $2/$10, intro price made permanent.)
- Opus 5.5 $4/$20. Fable/Mythos tiers $8-10 in (not relevant).
- Note: 4.7+ tokenizers produce ~30% more tokens for same text [V]. Batch = 50% off, stacks with caching [V]. Whether Haiku 5.5 supports vision: **[U] - assumed yes, verify**.

OpenAI [V https://developers.openai.com/api/docs/pricing]:
- gpt-5-nano $0.05 / $0.40 (batch half); gpt-6-luna $0.10 / $0.50; gpt-5.6-luna $0.20 / $1.20; gpt-5.4-nano $0.20/$1.25; gpt-5-mini $0.25 / $2.00; gpt-5.4-mini $0.75 / $4.50. Cached input ~10% of input; Batch 50% off. Vision capability per model **[U]** - check (nano/mini tiers historically accept images).

Google [V https://aistudio.google.com/docs/pricing (page truncated)]:
- gemini-2.5-flash-lite $0.10 / $0.40 (batch half; audio $0.30); gemini-3.1-flash-lite $0.25 / $1.50; gemini-3.5-flash-lite $0.30 / $2.50; gemini-3.6/3.8-flash $0.75 / $3.75 through 2026, **doubling to $1.50 / $7.50 on 2027-01-01**; gemini-3-flash-preview $0.50/$3. Context caching ~10% of input + $1/hr storage; batch 50% off. 2.5 series may be nearing deprecation **[U]**.

### 2.3 Per-operation estimates (token counts are my assumptions; image tokens vary by provider/size)
Assumptions: pantry/fridge photo ~1,500 image tokens + 800 prompt in, 600 out; recipe URL/text import ~4,000 in / 1,200 out (when JSON-LD is missing); weekly plan rerank+explain ~8,000 in / 2,000 out; receipt photo ~2,000 in / 800 out.

| Operation | Haiku 5.5 | gpt-5-nano | gemini-3.1-flash-lite | Sonnet 5.5 |
|---|---|---|---|---|
| Pantry photo (2.3k in/0.6k out) | ~$0.0005 | ~$0.0004 | ~$0.0015 | ~$0.011 |
| Recipe import (4k/1.2k) | ~$0.0010 | ~$0.0007 | ~$0.0028 | ~$0.020 |
| Weekly plan rerank (8k/2k) | ~$0.0018 | ~$0.0012 | ~$0.0050 | ~$0.036 |
| Receipt OCR (2.8k/0.8k) | ~$0.0007 | ~$0.0005 | ~$0.0019 | ~$0.014 |

A very active household (4 plans, 30 imports, 20 photos, 8 receipts per month) is roughly **$0.05 on Haiku 5.5 / nano-class, ~$0.40 on Sonnet-class**. Cost is essentially negligible on small tiers; **quality and reliability, not price, should choose the model**. Use cheap tier first, escalate to a mid-tier model on low-confidence/validation failure. Batch (-50%) is suitable for scheduled weekly plan generation and bulk imports; caching helps system prompt + household context (cache read ~10%, Sonnet 5.5/Opus 5.5 5%). Note Haiku 5.5 caching minimum prompt sizes apply [U].

### 2.4 Engineering notes
- Use structured outputs / JSON-schema tool calls; validate with the same schema as the MCP tools (one set of DTOs).
- Prefer deterministic parsing first (schema.org/Recipe JSON-LD, Microdata) - LLM only as fallback (see 02-import.md).
- Send downscaled images (~1024-1568 px long edge), strip EXIF/GPS, show privacy notice; never log images.

---

## 3. Shopping list and voice assistants (facts as of late 2026)

### Amazon Alexa
- Alexa **List Skills / List Management REST API for built-in lists were discontinued 2024-07-01** [V https://developer.amazon.com/en-US/docs/alexa/asr/about-asr.html (deprecated features page via search)]. Third-party apps can no longer be the backing store of "Alexa, add milk to my shopping list."
- What remains: a **custom skill with its own invocation name** ("Alexa, ask/tell <app> to add milk"). AnyList uses this; **since March 2026 Alexa (esp. with Alexa+) frequently ignores the "Ask/Tell AnyList" invocation and routes to the built-in list; unresolved, "only Amazon can fix this"** [V https://help.anylist.com/articles/alexa-issue-early-2026/]. Workarounds: "open AnyList" then command; disabling Alexa+.
- **Alexa+ for Builders** (Preview, July 2026): service providers can bring their own **MCP server** to Alexa+; Amazon inspects it and produces a package; Amazon Wallet checkout [V https://developer.amazon.com/alexaplus/blogs/2026/07/alexa-plus-new-ways-to-build-experiences]. No mention of lists. GA date unspecified. **Opportunity: our MCP server may be reusable for Alexa+ - worth applying to the preview; do not rely on it.**
- Other apps: Todoist - only syncs the two default Alexa lists (label-based) / integration status conflicting [U]; Bring - "Ask Bring to..." skill, doesn't touch Alexa lists [U secondary]; OurGroceries - works via skill with renamed lists [U, 2024 posts].
- **Home Assistant**: 2026.7 added to-do platform to the Alexa Devices integration (Alexa lists as HA todo entities) [secondary: smarthome.yoavmor.com]; HACS integration `ha-alexa-todo-lists` [U]. Common pattern = HA automation syncing Alexa list <-> AnyList/Bring/Todoist.

### Google
- Google Assistant ended third-party Notes & Lists integration (AnyList, Bring, Any.do) in **June 2023**; only Google Keep remained [secondary: androidpolice/piunikaweb]. Gemini cannot read Bring lists [U secondary]. Aug 2026: bug broke Google Home's Keep shopping-list integration [secondary: 9to5google 2026-08-25].
- **Keep API**: official Google Keep API is Workspace-enterprise only (service accounts/domain-wide delegation) [U - prior knowledge; the Keep API MCP is present in this environment's tool list but consumer access unverified]. Treat as unavailable for consumers.
- Gemini extensions for third-party apps: no evidence found [U]. Gemini as MCP client in consumer app unverified.

### Apple
- No server-side API to Reminders. Options: (a) native iOS app with **EventKit** + **App Intents** (Siri "add milk to <app>") [prior knowledge U]; (b) **CalDAV VTODO**: iOS lets users add a CalDAV account whose reminder lists appear in Reminders and **Siri can add to them**; sync reliability is poorly regarded, newer Reminders features not exposed [secondary Apple discussions; U on iOS 26 specifics]; (c) **Shortcuts** with URL/webhook actions (user-built) calling our REST API; (d) PWA cannot hook Siri. 

### Home Assistant as bridge
- HA `todo` entities are the common denominator: integrations exist for Alexa lists, AnyList (custom), Bring!, Todoist, Mealie, Google Keep (limited), CalDAV [V HA docs https://www.home-assistant.io/integrations/todo/ ; secondary]. Provide an **HA custom integration or document the REST/webhook API** so HA users wire it to Alexa/Google/Apple. Also HA Assist (local voice) can add to shopping list.

### IFTTT/webhooks
- Provide webhook endpoints + Zapier/Make/n8n-friendly REST; IFTTT applets for Alexa/Google triggers exist (Google Assistant "say a phrase" triggers still work via IFTTT [U]). Low investment, low reliability.

### Grocery services
- **Instacart Developer Platform**: public API (self-service key; creates Instacart-hosted **shopping list page** `POST /idp/v1/products/products_link` and **recipe page** `/idp/v1/products/recipe`, returns a link; no data access) vs Partner API (review + agreement) [V https://docs.instacart.com/developer_platform_api, https://docs.instacart.com/developer_platform_api/api/products/create_shopping_list_page]. Cache the URL; regenerate on change. Instacart availability US/Canada only.
- **Kroger API**: product/location search with client credentials; cart add requires user OAuth auth-code with `cart.basic:write`; cart read only for partners [U - third-party wrappers; verify at developer.kroger.com].
- **Walmart**: not researched [U]; affiliate/add-to-cart URL approaches historically exist.
- Amazon Fresh/Whole Foods: no public API [U].

### Ranked integration strategy
1. **Our own list is the source of truth; make it great on phone (PWA, offline, check-off, share) and expose it through MCP** (user can say "add milk to my list" to Claude/ChatGPT voice mode - Claude and ChatGPT mobile apps have voice [U]). Zero platform dependency.
2. **Export/share**: copy as text, share link (read-only), `.ics`/CalDAV feed; **"Send to Instacart"** link (public IDP) for US users; Kroger cart later.
3. **Open protocol bridge**: expose list as **CalDAV VTODO** (iOS Reminders/Siri gets it free; Thunderbird, Tasks.org on Android; Home Assistant CalDAV) *plus* REST webhooks. Implement a minimal CalDAV subset (e.g. embed `Radicale`-like logic or hand-roll PROPFIND/REPORT/PUT for VTODO) - moderate effort, treat as beta. Alternative lower-effort: HA custom integration.
4. **Alexa**: custom skill ("tell Kung Food add milk") with account linking to our OAuth server - works but unreliable invocation per AnyList's experience; apply to Alexa+ for Builders MCP preview. Low priority.
5. **Google Home**: nothing official; rely on HA bridge or IFTTT. Don't invest.
6. **Native Apple app with App Intents** only if a native app is planned.

### Two-way sync design (for any list backend: CalDAV, HA, Todoist, etc.)
- Items have a stable `id`, `updatedAt`, `deletedAt` (tombstone), `externalId`+`etag` per connector, normalized `name` and optional quantity/unit/category.
- Connector loop: pull remote changes since last sync token (CalDAV `sync-token`/ctag, HA state events, Todoist sync API), diff against last-known snapshot per connector, apply three-way field merge (remote vs local vs base) with last-writer-wins by field timestamp; checked state is a field. Never hard-delete before tombstone propagated; idempotent upserts keyed by `externalId`; match unmatched remote items by normalized name to avoid duplicates; echo suppression (ignore changes whose etag we wrote).
- Voice-added free text lands in an "inbox" and is parsed by dictionary first (alias table -> canonical ingredient), LLM only if key available.

---

## 4. Pantry cataloguing from photos

### Vision LLM accuracy (evidence is thin)
- No public benchmark found for quantity accuracy on fridge/pantry photos [V absence]. Adjacent evidence: recognition accuracy ~98% on clean product images but ~75% when blur/rotation/framing problems exist; counting is a known weakness; VLMs over-describe and hallucinate items ("well-stocked"); items hidden behind others cannot be reported; detector baselines mislabel 26% vs 13% for detector+classifier in a fridge study [secondary arXiv papers via search; U for transfer to current models].
- Design implication: treat output as **proposals with confidence**; ask for items *clearly visible*, label-readable only; never auto-commit; count only when countable; prefer "have/low/out" tiers.

### UX best practice
1. Photo (multi-photo, shelf-by-shelf, wide + close-ups) -> **proposed items list** with checkboxes, editable name/qty tier, confidence badge, thumbnail crops if bounding boxes available -> confirm -> merge into pantry with alias matching to canonical ingredient (dedupe with existing).
2. **Receipt OCR** (best accuracy for what was bought; map abbreviations via LLM), ideally from email receipts/loyalty exports.
3. **Barcode**: `BarcodeDetector` API (Chromium/Android only; not Safari/Firefox [U]) with **zxing-wasm** polyfill (WASM, works everywhere) + Open Food Facts lookup (free).
4. **Fuzzy quantities**: have / low / out (plus optional exact for staples like eggs); "staples" assumed present (salt, oil) via an "always have" list.
5. Scan only the goal needed: e.g. "what's missing for this plan" not full inventory.

### How other apps handle it (limited verification) [U unless noted]
- **Grocy**: exact stock, barcodes, due dates, consume/purchase flows, full tracking - powerful, high maintenance; hobbyist audience. **KitchenOwl**: lists + recipes + expenses, light/no real pantry [V per app listing]. **Pantry Check**, **SuperCook** (what can I make from what I have), **Cooklist** (loyalty-card purchase import auto-populates), **Samsung Food** (pantry + recipes, device integrations): could not verify specifics from sources found.
- Why people abandon: every cooking/shopping/consuming event requires manual updates; stale data -> wrong suggestions -> distrust. [U - commonly reported, no study fetched]
- What reduces burden: auto-decrement on "cooked" (deduct recipe ingredients, with undo), **shopping-list check-off -> add to pantry** (with have-tier), receipt/loyalty import, expiry nudges only for perishables with defaults by category, periodic "quick confirm" cards ("still have chicken thighs?"), decay assumptions (perishables assumed gone after N days unless reconfirmed), pantry as *soft* signal for planning not hard constraint.

---

## 5. Meal-planning algorithm

### Published approaches (partial matches) [V via search]
- LLM generates candidates + LLM rates preference, then **integer quadratic programming selects the menu** (arXiv 2503.04734, "What can LLMs do for sustainable food?"); extensible to nutrition/cost.
- HeaSE (RecSys '24, ACM 10.1145/3640457.3688193): retrieval by macros then **LLM reranking**.
- Optimal meal schedule via LLM extraction + binary integer programming (arXiv 2511.18483).
- ShanLiangRen (arXiv 2610.07886): LLM proposes daily plans, deterministic nutrition checks repair them; ICML 2026 "Agentic Numeric Optimization for Nutrition Planning" LLM orchestrator + numeric optimizer.
- Open source planners: Mealie, Tandoor, KitchenOwl have manual/random planners only (rule-based randomness) [U]; Mealie meal-plan rules by tag/day [U].
- Consensus: **LLM-only plans violate hard constraints and are unstable; solver/scoring handles constraints; LLM is best at taste, explanation, substitutions, free-text preferences.**

### Recommended design: "generate -> score/solve -> explain", all stages as MCP tools
1. **Candidate pool** (deterministic SQL/search): filter by hard constraints (diet/allergens per member, max time per day-of-week, equipment, excluded recipes), recipes the household can access (own + cookbooks).
2. **Per-recipe score** (explainable weighted sum, weights user-tunable): rating (per-person, kids weighted by "must-please" flag), recency penalty (days since last cooked, exponential decay), variety (cuisine/protein/method vs already chosen), seasonality, pantry coverage (fraction of ingredients on hand, perishables expiring soon bonus), cost optional.
3. **Plan assembly**: small combinatorial problem (<=7-14 slots, pool ~50-200) - solve with **OR-Tools CP-SAT (Google.OrTools NuGet, .NET supported)** or a simple beam search / greedy+local search (swap neighbors). Constraints: N dinners, nights out/locked slots, per-day time budget, **leftover pairing** (a "cook once eat twice" recipe occupies slot d and a lunch/dinner slot d+1 with portion multiplier), **ingredient reuse**: bonus for sharing perishable ingredients across slots (set-cover-ish objective: minimize distinct perishables or leftover-quantity waste using pack-size model), max repeats of same protein, balance (>=1 veg-forward, <=2 heavy). Return top-K plans with per-term score breakdown.
4. **LLM layer (optional)**: rerank top-K / propose swaps from free-text instructions ("something light after Tuesday's pizza"), write the rationale, fill gaps by *suggesting new recipes to import*. LLM cannot alter plan without passing the validator (`validate_plan` re-checks hard constraints).
5. **Interaction tools**: `propose_meal_plan(constraints, locked_slots)` returns plan + score breakdown + violated soft constraints; `swap_meal(slot, reason)` returns alternatives; `commit_meal_plan`. When driven by Claude/ChatGPT, the model does steps 4 itself using the returned breakdown; the server guarantees constraints and keeps data authoritative. Same engine serves scheduled generation (no LLM or one cheap reranking call).
- Ratings: per-person 1-5 or thumbs + "would eat again"; infer per-household aggregate; kids' ratings carry veto power for must-please.

---

## 6. Collaboration / sharing

### Models used by good apps (prior knowledge, [U] unless stated)
- **Household** (AnyList, OurGroceries, Cozi): shared lists, meal plan and pantry via household membership + invite link/code; one account can be in multiple households.
- **Cookbooks/collections** with roles (owner/editor/viewer) (Paprika lacks sharing; Mela/Crouton share via iCloud; Tandoor/Mealie have spaces/groups, public share links).
- **Public share links** (read-only, unguessable token, revocable, optional expiry) - Mealie, Tandoor, AnyList recipe links; render with schema.org JSON-LD for SEO/import.
- **Fork/copy with attribution** (`forkedFrom` pointer, source URL retained, license/creator metadata); sync-back suggestions optional.
- **Suggestions**: non-owners propose changes (diff of fields) that owner accepts - lightweight PR model; also "suggest a meal for Thursday" in plan.
- Real-time expected for the **shopping list** (check-off in store while partner adds items) and **meal plan editing**; not needed for recipe editing.

### Tech options in .NET
| Option | Fit |
|---|---|
| **SignalR** (WebSockets, groups per household) | native in ASP.NET Core; push "entity X changed" events; scale-out needs Redis/Azure SignalR backplane for >1 instance |
| Server-Sent Events | simpler, one-way, enough for list updates; works with HTTP/2; trivial behind proxies |
| Yjs / Automerge (CRDT) | needed only for concurrent rich-text/long-form editing; heavy, history growth, server-side .NET support limited (Yjs ports like YDotNet exist [U]) |
| LWW with **field-level merge** + version/ETag | simple; matches data shape (items with a few fields) |

### Recommendation
- **Server is authoritative; each row has `version` (or per-field `updatedAt` HLC)**; client sends patches of changed fields only; server merges field-by-field (LWW per field), returns canonical state; conflicts on same field are rare and resolved by latest write. Shopping list item check-off as idempotent set operations; tombstones for deletes; offline queue in the PWA (IndexedDB) replays patches.
- Push with **SignalR** (or SSE if you want fewer moving parts): channel per household; message = `{entity, id, version}` -> client refetches/patches. Single instance needs no backplane; add Redis when scaling.
- No CRDT library in v1. Reconsider only if a collaborative rich-text notes/steps editor is added.
- The same change feed powers MCP-driven edits (so a Claude/ChatGPT change appears live in the household's phone) and webhooks/CalDAV sync tokens (monotonic change sequence per household).

---

## Biggest uncertainties to re-verify before build
1. ChatGPT: can Plus/Pro consumers use **write** tools on custom MCP servers? Conflicting official/secondary sources.
2. Haiku 5.5 / gpt-6-luna / flash-lite vision support and image-token costs.
3. Alexa+ for Builders MCP path GA/terms; whether Alexa fixes skill invocation.
4. Gemini consumer app MCP/connector support.
5. Kroger/Walmart cart API terms (not fetched from official docs).
6. Sampling in claude.ai/ChatGPT (assumed absent; spec deprecating it anyway).

## Sources
- https://claude.com/docs/connectors/building/authentication
- https://claude.com/docs/connectors/building/submission
- https://claude.com/docs/connectors/building/mcp-apps/getting-started.md
- https://developers.openai.com/apps-sdk/build/mcp-server
- https://developers.openai.com/apps-sdk/build/auth
- https://developers.openai.com/apps-sdk/build/chatgpt-ui
- https://developers.openai.com/plugins/deploy/app-review.md
- https://developers.openai.com/plugins/deploy/submission.md
- https://help.openai.com/en/articles/12584461-developer-mode-and-mcp-connectors
- https://blog.modelcontextprotocol.io/posts/2026-01-26-mcp-apps/
- https://modelcontextprotocol.io/docs/2026-07-28/learn/client-concepts
- https://platform.claude.com/docs/en/about-claude/pricing
- https://developers.openai.com/api/docs/pricing
- https://aistudio.google.com/docs/pricing
- https://developer.amazon.com/alexaplus/blogs/2026/07/alexa-plus-new-ways-to-build-experiences
- https://developer.amazon.com/en-US/docs/alexa/asr/about-asr.html
- https://help.anylist.com/articles/alexa-issue-early-2026/
- https://www.home-assistant.io/integrations/any_list/ , https://www.home-assistant.io/integrations/todo/
- https://smarthome.yoavmor.com/home-assistant/sync-alexa-shopping-list-anylist-home-assistant-no-nodered/
- https://9to5google.com/2026/08/25/google-home-keep-integration-broken-due-to-bug/
- https://www.androidpolice.com/google-assistant-ending-support-third-party-notes-lists/
- https://docs.instacart.com/developer_platform_api
- https://docs.instacart.com/developer_platform_api/api/products/create_shopping_list_page
- https://arxiv.org/pdf/2503.04734 ; https://arxiv.org/abs/2511.18483v1 ; https://unpaywall.org/10.1145%2F3640457.3688193
- https://geminicli.com/docs/tools/mcp-server/
