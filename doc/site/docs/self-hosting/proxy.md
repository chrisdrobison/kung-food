---
title: Put it behind HTTPS
description: The public address, passkeys and TLS behind a reverse proxy.
---

# Put it behind HTTPS

The API serves plain HTTP on `127.0.0.1:8080`. Put a reverse proxy in front of it to terminate TLS.

## The public origin

- **Passkeys require HTTPS** on any host except `localhost`, and are bound to the host name in `KUNG_FOOD_HOST`.
- **Absolute URLs** the API generates, such as the OAuth issuer and public cookbook links, use the configured origin, not the request's `Host`. A wrong value breaks Claude and ChatGPT sign-in.

The compose file sets [`Passkeys:ServerDomain`](../configuration/reference.md#passkeys) to `KUNG_FOOD_HOST` and `Passkeys:Origins:0` to `https://` plus that host.

## Caddy

[Caddy](https://caddyserver.com/docs/quick-starts/reverse-proxy) obtains and renews certificates automatically. A complete `Caddyfile`:

```text
recipes.example.com {
	reverse_proxy 127.0.0.1:8080
}
```

Open ports 80 and 443, then start Caddy.

## Other proxies

The proxy must:

- pass the original `Host` header,
- set `X-Forwarded-Proto: https`,
- allow WebSocket upgrades (used by SignalR),
- allow large request bodies (photo uploads, household restores).

The compose file sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, so the API trusts `X-Forwarded-Proto` from any client. This is safe only while port 8080 is reachable from the proxy alone, as binding to `127.0.0.1` ensures.

## Public access for assistants

Claude and ChatGPT call the MCP server from their own infrastructure, so to [connect them](../connect.md) the site must be reachable from the internet on port 443. Claude Code only needs network access to the site from the machine it runs on.

A site that resolves to a private or VPN address can't be connected, even when the phone or computer running the assistant can open it. If you can't open port 443, use a public tunnel such as [Cloudflare Tunnel](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/) or [Tailscale Funnel](https://tailscale.com/docs/features/tailscale-funnel).

If Claude can't reach the site, check for a firewall, CDN or bot-protection rule that blocks automated requests. Exempt these paths:

- `/mcp`
- `/oauth/*`
- `/.well-known/*`

To check access, open `https://recipes.example.com/.well-known/oauth-protected-resource/mcp` from outside your network. It returns JSON.
