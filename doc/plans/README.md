# Plans

Planning documents for Kung Food. They state intent; what is built and not built is in the roadmap, [08-roadmap.md](08-roadmap.md), and why a choice was made is in the [decision index](../decisions/README.md). The system's shape is in [../architecture](../architecture/README.md). Evidence behind the plans is in [../research](../research); claims there are tagged verified or unverified.

| # | Document | Covers |
|---|---|---|
| 00 | [Vision and scope](00-vision-and-scope.md) | Principles, frustrations mapped to features, what research changed, added features, non-goals |
| 01 | [Architecture](01-architecture.md) | Stack, ports and adapters plus vertical slices, frontend recommendation, testing, agent context |
| 02 | [Domain model](02-domain-model.md) | Entities, vocabulary, invariants, editor implications |
| 03 | [Import](03-import.md) | Pipeline, sources, JSON-LD explained |
| 04 | [Measurement and scaling](04-measurement-and-scaling.md) | Quantity engine, rounding, weight conversion, anchor scaling |
| 05 | [AI, MCP and planning](05-ai-mcp-and-planning.md) | Model gateway, MCP server, meal planner, cookbook organisation |
| 06 | [Shopping, pantry and collaboration](06-shopping-pantry-collaboration.md) | List and voice assistants, pantry capture and fit, sharing model |
| 07 | [UX and visual design](07-ux-design.md) | Layout principles, three visual directions |
| 08 | [Roadmap](08-roadmap.md) | Phases, exit criteria, decisions needed |
| 10 | [Documentation site](10-docs-site.md) | Landing page, docs sections, generated configuration reference, Firebase deploy workflow |
| 11 | [Instance admin](11-instance-admin.md) | The back office: first admin, sign-up mode and invites, disabling accounts, suspending and deleting households, model budgets, storage used and quotas, audit log |
| 12 | [Design upgrade](12-design-upgrade.md) | Colours and type, rules for every screen, 19 slices, what each must keep; the drawings are in [doc/design](../design/README.md) |

## Conventions

1. Each plan states decisions, behaviour as Given/When/Then scenarios, phasing and open questions.
2. The scenarios become acceptance criteria on GitHub issues.
3. When a decision is made or reversed, record it in `doc/decisions/` and update the plan in the same change.
