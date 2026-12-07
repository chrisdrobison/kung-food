# Architecture overview

Living document. Update it in the same change that alters the structure it describes. Rationale is in [../plans/01-architecture.md](../plans/01-architecture.md).

Current state: solution skeleton plus a minimal Vue app in `src/web/` started by the AppHost and served by the API host in production. Everything else in the diagram is still planned.

```mermaid
flowchart LR
    subgraph Driving["Ways in (driving adapters)"]
        UI["Vue web app<br/>installable, works offline"]
        API["HTTP API"]
        MCP["MCP server<br/>Claude, ChatGPT"]
        JOBS["Background jobs"]
    end

    MED{{"Wolverine bus<br/>commands, queries, durable jobs"}}

    subgraph Core["Application core"]
        direction TB
        SL["Use-case slices<br/>Recipes, Import, Planning,<br/>Pantry, Shopping, Households"]
        DOM["Domain<br/>Recipe, Food, Plan, Proposal"]
        KIT["Kitchen engine<br/>quantities, scaling, rounding"]
        PORTS["Ports"]
        SL --> DOM
        SL --> KIT
        SL --> PORTS
    end

    subgraph Driven["Ways out (driven adapters)"]
        PG[("PostgreSQL<br/>FTS, trigram, pgvector")]
        BLOB[("Blob store<br/>S3 compatible")]
        LLM["Model providers<br/>Anthropic, OpenAI, local"]
        FETCH["Page fetchers<br/>HTTP, Playwright"]
        EXT["Google Drive, CalDAV,<br/>webhooks, barcode lookups"]
    end

    UI --> API
    API --> MED
    MCP --> MED
    JOBS --> MED
    MED --> SL
    PORTS --> PG
    PORTS --> BLOB
    PORTS --> LLM
    PORTS --> FETCH
    PORTS --> EXT
    KIT -. "TypeScript port, same golden tables" .-> UI
```

## Rules

1. Dependencies point inward. The core references no adapter. `tests/KungFood.Architecture.Tests/DependencyRules.cs` enforces this.
2. Transports hold no logic: map, send through the message bus, map back.
3. Handlers reach the outside world only through ports, injected normally.
4. One slice does not call another slice's handler.
5. Every query and command is scoped to a household.

## Module pages

Add one page per module here as each is built: purpose, ports, invariants, key decisions.
