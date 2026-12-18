---
title: Put it behind HTTPS
description: The public address, passkeys and TLS behind a reverse proxy.
---

# Put it behind HTTPS

The API speaks plain HTTP on `127.0.0.1:8080`. A reverse proxy in front of it gets the TLS certificate and is the only thing the internet reaches.

## Why the address matters

- **Passkeys need HTTPS** on any host but `localhost`, and they are bound to the host name in `KUNG_FOOD_HOST`.
- **Every absolute address the site makes**, such as the OAuth issuer an assistant checks and the link to a public cookbook, comes from that origin, never from the request. A wrong value breaks sign-in from Claude and ChatGPT.

The compose file sets [`Passkeys:ServerDomain`](../configuration/reference.md#passkeys) to `KUNG_FOOD_HOST` and the first of `Passkeys:Origins` to `https://` and that host.

## Caddy

[Caddy](https://caddyserver.com/docs/quick-starts/reverse-proxy) gets and renews a certificate by itself. A whole `Caddyfile`:

```text
recipes.example.com {
	reverse_proxy 127.0.0.1:8080
}
```

Open ports 80 and 443 to the machine, then start Caddy. Nothing else is needed.

## Another proxy

Any proxy works if it:

- passes the original `Host` header,
- sets `X-Forwarded-Proto` to `https`,
- allows WebSocket upgrades, which live updates use,
- allows large request bodies, for photos and restoring a household's download.

The compose file sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, so the API trusts `X-Forwarded-Proto` from any sender. That is safe only while port 8080 is closed to everything but the proxy, as `127.0.0.1` keeps it.

## Assistants need a public address

Claude and ChatGPT reach the MCP server from their own clouds, not from your computer. To [connect them](../connect.md), the site must be reachable from the internet on port 443. Claude Code, run on a machine that can reach the site, has no such need.
