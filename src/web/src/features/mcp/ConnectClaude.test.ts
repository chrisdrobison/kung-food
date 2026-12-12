import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AccessTokenDetail } from '@/api'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const tokensPath = `${base}/access-tokens`
const secret = 'kf_Zm9vYmFyYmF6cXV4Zm9vYmFyYmF6cXV4Zm9vYmFyYmE'
const first = '7d6b0b1e-0000-4000-8000-000000000001'
const made = '7d6b0b1e-0000-4000-8000-000000000009'

type Answer = (request: Request) => Response | Promise<Response>

let tokens: AccessTokenDetail[]
let sent: string[]
let browser: ReturnType<typeof stubPasskeyBrowser>

async function open(extra: Record<string, Answer> = {}) {
  const answers: Record<string, Answer> = {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/households': () => Response.json([household]),
    [`GET ${base}/eaters`]: () => Response.json([]),
    [`GET ${tokensPath}`]: () => Response.json(tokens),
    [`POST ${tokensPath}`]: async (request) => {
      const body = await request.json()
      sent.push(`POST ${body.name} ${body.permission}`)
      const row = { id: made, name: String(body.name), createdAt: '2026-12-16T10:00:00Z', permission: body.permission }
      tokens = [...tokens, row]
      return Response.json({ ...row, secret }, { status: 201 })
    },
    [`DELETE ${tokensPath}/${first}`]: () => {
      sent.push('DELETE first')
      tokens = tokens.filter((t) => t.id !== first)
      return new Response(null, { status: 204 })
    },
    [`DELETE ${tokensPath}/${made}`]: () => {
      sent.push('DELETE made')
      tokens = tokens.filter((t) => t.id !== made)
      return new Response(null, { status: 204 })
    },
    ...extra,
  }
  const app = await mountRoutedApp('/account', answers, true)
  await vi.waitFor(() => expect(section(app).getAttribute('data-state')).not.toBe('loading'))
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-mcp]')!
const hook = (app: Mounted, name: string) => section(app).querySelector<HTMLElement>(`[data-mcp-${name}]`)
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const inDialog = (name: string) => dialog()!.querySelector<HTMLButtonElement>(`[data-mcp-${name}]`)!
const radio = (app: Mounted, which: 'read' | 'change') =>
  hook(app, `permission-${which}`)!.closest('label')!.querySelector<HTMLElement>('[role="radio"]')!
const click = (element: Element | null | undefined) => (element as HTMLElement).click()

async function makeOne(app: Mounted, name = 'Claude Code on my laptop') {
  const field = hook(app, 'name') as HTMLInputElement
  field.value = name
  field.dispatchEvent(new Event('input', { bubbles: true }))
  click(hook(app, 'make-button'))
  await vi.waitFor(() => expect(hook(app, 'token')).not.toBeNull())
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  tokens = [{ id: first, name: 'Old laptop', createdAt: '2026-12-01T09:00:00Z', lastUsedAt: '2026-12-10T09:00:00Z', permission: 'ReadOnly' }]
  sent = []
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})

afterEach(() => {
  browser.restore()
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('the Connect Claude section on the account page', () => {
  it('lists each token by name with when it was made and last used, or that it was never used, and never a secret', async () => {
    tokens = [...tokens, { id: made, name: 'Phone', createdAt: '2026-12-15T09:00:00Z', lastUsedAt: null, permission: 'ChangeShoppingList' }]
    const app = await open()

    const rows = [...section(app).querySelectorAll('[data-mcp-token-row]')]
    expect(section(app).querySelector('h2')!.textContent).toBe('Connect Claude')
    expect(rows.map((r) => text(r.querySelector('[data-mcp-token-name]')))).toEqual(['Old laptop', 'Phone'])
    expect(text(rows[0]!.querySelector('[data-mcp-token-made]'))).toBe('Made on 1 December 2026')
    expect(text(rows[0]!.querySelector('[data-mcp-token-used]'))).toBe('Last used 10 December 2026')
    expect(text(rows[1]!.querySelector('[data-mcp-token-used]'))).toBe('Never used')
    expect(hook(app, 'token')).toBeNull()
  })

  it('says in plain words that a token lets its holder read the household and to revoke it if it leaks', async () => {
    const app = await open()

    expect(text(hook(app, 'warning'))).toContain('Whoever holds a token can read this household')
    expect(text(hook(app, 'warning'))).toContain('revoke it')
  })

  it('says a token that can change the shopping list can also change it, and never promises that no token changes anything', async () => {
    const app = await open()

    expect(text(hook(app, 'warning'))).toContain('can also add to the shopping list, check items off and remove them')
    expect(text(hook(app, 'explanation'))).not.toContain('It can only read')
  })

  it('offers a named choice of what a token may do, read only first and chosen', async () => {
    const app = await open()

    const group = hook(app, 'permission')!
    expect(group.getAttribute('role')).toBe('radiogroup')
    expect(group.getAttribute('aria-label')).toBe('What the token may do')
    expect(text(hook(app, 'permission-read'))).toBe('Read only')
    expect(text(hook(app, 'permission-change'))).toBe('Read and change the shopping list')
    expect(radio(app, 'read').getAttribute('aria-checked')).toBe('true')
    expect(radio(app, 'change').getAttribute('aria-checked')).toBe('false')
    expect(text(hook(app, 'permission-note'))).toContain('can only read: it changes nothing')
  })

  it('says what a token that changes the shopping list can do when that is chosen, and sends the choice', async () => {
    const app = await open()

    click(hook(app, 'permission-change'))
    await vi.waitFor(() => expect(radio(app, 'change').getAttribute('aria-checked')).toBe('true'))
    expect(text(hook(app, 'permission-note'))).toContain('add items, check them off and remove them')
    expect(text(hook(app, 'permission-note'))).not.toContain('changes nothing')
    await makeOne(app)

    expect(sent).toEqual(['POST Claude Code on my laptop ChangeShoppingList'])
  })

  it('shows each token\'s permission in the list', async () => {
    tokens = [...tokens, { id: made, name: 'Phone', createdAt: '2026-12-15T09:00:00Z', lastUsedAt: null, permission: 'ChangeShoppingList' }]
    const app = await open()

    const rows = [...section(app).querySelectorAll('[data-mcp-token-row]')]
    expect(rows.map((r) => text(r.querySelector('[data-mcp-token-permission]')))).toEqual(['Read only', 'Can change the shopping list'])
  })

  it('makes a token and shows it once with the server address and the Claude Code command to copy', async () => {
    const app = await open()

    await makeOne(app)

    expect(sent).toEqual(['POST Claude Code on my laptop ReadOnly'])
    expect((hook(app, 'token') as HTMLInputElement).value).toBe(secret)
    expect((hook(app, 'token') as HTMLInputElement).readOnly).toBe(true)
    expect((hook(app, 'address') as HTMLInputElement).value).toBe(`${window.location.origin}/mcp`)
    expect(text(hook(app, 'command'))).toBe(
      `claude mcp add --transport http kung-food ${window.location.origin}/mcp --header "Authorization: Bearer ${secret}"`,
    )
    expect(text(hook(app, 'shown-once'))).toContain('shown only now')
    expect(hook(app, 'copy-token')!.getAttribute('aria-label')).toBe('Copy the token')
    expect(hook(app, 'copy-address')!.getAttribute('aria-label')).toBe('Copy the server address')
    expect(hook(app, 'copy-command')!.getAttribute('aria-label')).toBe('Copy the Claude Code command')
    await vi.waitFor(() => expect(section(app).querySelectorAll('[data-mcp-token-row]')).toHaveLength(2))
    expect(section(app).querySelector('[data-mcp-list]')!.textContent).not.toContain(secret)
  })

  it('copies the command and says it did', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText } })
    const app = await open()
    await makeOne(app)

    click(hook(app, 'copy-command'))

    await vi.waitFor(() => expect(text(hook(app, 'announcement'))).toBe('The command was copied.'))
    expect(writeText).toHaveBeenCalledWith(expect.stringContaining(`Bearer ${secret}`))
  })

  it('says it could not copy when the browser refuses, and leaves the text to copy by hand', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText: vi.fn().mockRejectedValue(new Error('no')) } })
    const app = await open()
    await makeOne(app)

    click(hook(app, 'copy-token'))

    await vi.waitFor(() => expect(text(hook(app, 'announcement'))).toContain('could not be copied'))
    expect(hook(app, 'token')).not.toBeNull()
  })

  it('asks for a name before it makes a token', async () => {
    const app = await open()

    click(hook(app, 'make-button'))

    await vi.waitFor(() => expect(text(section(app))).toContain('Name the token'))
    expect(sent).toEqual([])
  })

  it('asks before revoking, then drops the token from the list', async () => {
    const app = await open()

    click(hook(app, 'revoke'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    expect(text(dialog())).toContain('Old laptop')
    expect(text(dialog())).toContain('stops working at once')
    expect(sent).toEqual([])
    click(inDialog('revoke-cancel'))
    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(sent).toEqual([])

    click(hook(app, 'revoke'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(inDialog('revoke-yes'))

    await vi.waitFor(() => expect(hook(app, 'none')).not.toBeNull())
    expect(sent).toEqual(['DELETE first'])
  })

  it('gives each Revoke the token it belongs to as its accessible name', async () => {
    const app = await open()

    expect(hook(app, 'revoke')!.getAttribute('aria-label')).toBe('Revoke Old laptop')
  })

  it('hides a shown token when that token is revoked', async () => {
    const app = await open()
    await makeOne(app)
    await vi.waitFor(() => expect(section(app).querySelectorAll('[data-mcp-revoke]')).toHaveLength(2))

    click(section(app).querySelectorAll<HTMLElement>('[data-mcp-revoke]')[1])
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(inDialog('revoke-yes'))

    await vi.waitFor(() => expect(hook(app, 'token')).toBeNull())
    expect(sent).toContain('DELETE made')
  })

  it('shows what the server refused with and reads the list again', async () => {
    const app = await open({
      [`POST ${tokensPath}`]: () =>
        Response.json(
          { type: 'urn:kungfood:problem:access-token-limit-reached', title: 'Too many tokens', status: 409, detail: 'You already have 10 tokens. Revoke one first.' },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })
    const field = hook(app, 'name') as HTMLInputElement
    field.value = 'One more'
    field.dispatchEvent(new Event('input', { bubbles: true }))

    click(hook(app, 'make-button'))

    await vi.waitFor(() => expect(text(hook(app, 'problem'))).toContain('Revoke one first'))
    expect(hook(app, 'token')).toBeNull()
  })

  it('stops at ten tokens and says why', async () => {
    tokens = Array.from({ length: 10 }, (_, i) => ({
      id: `7d6b0b1e-0000-4000-8000-0000000001${String(i).padStart(2, '0')}`,
      name: `Token ${i}`,
      createdAt: '2026-12-01T09:00:00Z',
      permission: 'ReadOnly' as const,
    }))
    const app = await open()

    expect(text(hook(app, 'full'))).toContain('the most there can be')
    expect((hook(app, 'make-button') as HTMLButtonElement).disabled).toBe(true)
  })

  it('says the tokens could not be read, and tries again', async () => {
    let fail = true
    const app = await open({ [`GET ${tokensPath}`]: () => (fail ? Response.error() : Response.json(tokens)) })
    expect(section(app).getAttribute('data-state')).toBe('failed')

    fail = false
    click(hook(app, 'retry'))

    await vi.waitFor(() => expect(section(app).getAttribute('data-state')).toBe('ready'))
  })

  it('says it needs a connection while offline and asks for nothing', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open()

    expect(section(app).getAttribute('data-state')).toBe('offline')
    expect(text(hook(app, 'offline'))).toBe('Access tokens need a connection.')
    expect(hook(app, 'make-button')).toBeNull()
    expect(app.requests.some((r) => new URL(r.url).pathname === tokensPath)).toBe(false)
  })
})
