import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { OAuthConnectionDetail } from '@/api'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household } from '@/test/recipeFakes'
import { chooseFromMenu, menuButton } from '@/test/menus'
import { stubViewport } from '@/test/viewport'

const claude = '7d6b0b1e-0000-4000-8000-0000000000a1'
const chatgpt = '7d6b0b1e-0000-4000-8000-0000000000a2'

type Answer = (request: Request) => Response | Promise<Response>

let connections: OAuthConnectionDetail[]
let sent: string[]
let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void } | null = null

async function open(extra: Record<string, Answer> = {}) {
  const answers: Record<string, Answer> = {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/households': () => Response.json([household]),
    'GET /api/oauth/connections': () => Response.json(connections),
    [`DELETE /api/oauth/connections/${claude}`]: () => {
      sent.push('DELETE claude')
      connections = connections.filter((c) => c.id !== claude)
      return new Response(null, { status: 204 })
    },
    ...extra,
  }
  const app = await mountRoutedApp('/account', answers, true)
  mounted = app
  await vi.waitFor(() => expect(section(app).getAttribute('data-state')).not.toBe('loading'))
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-connections]')!
const hook = (app: Mounted, name: string) => section(app).querySelector<HTMLElement>(`[data-connections-${name}]`)
const rows = (app: Mounted) => [...section(app).querySelectorAll<HTMLElement>('[data-connection]')]
const cell = (row: Element, name: string) => text(row.querySelector(`[data-connection-${name}]`))
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const inDialog = (name: string) => dialog()!.querySelector<HTMLButtonElement>(`[data-connection-${name}]`)!
const click = (element: Element | null | undefined) => (element as HTMLElement).click()

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  connections = [
    {
      id: claude,
      clientHost: 'claude.ai',
      clientName: 'Claude',
      householdId: household.id,
      householdName: 'Home',
      permissions: ['ChangeShoppingList', 'ChangeCookLog'],
      createdAt: '2026-12-15T09:30:00Z',
    },
    {
      id: chatgpt,
      clientHost: 'chatgpt.com',
      clientName: 'ChatGPT',
      householdId: '7d6b0b1e-0000-4000-8000-0000000000b1',
      permissions: [],
      createdAt: '2026-12-14T09:30:00Z',
    },
  ]
  sent = []
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})

afterEach(() => {
  mounted?.unmount()
  mounted = null
  browser.restore()
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

const end = (app: Mounted, host: string) => chooseFromMenu(menuButton(section(app), `More for ${host}`)!, 'End connection')

describe('the Connections section on the account page', () => {
  it('lists each connection by the client’s host, with what it may do and the household in one value, and a menu named for the host', async () => {
    const app = await open()

    expect(section(app).querySelector('h2')!.textContent).toBe('Connections')
    expect(rows(app).map((r) => cell(r, 'host'))).toEqual(['claude.ai', 'chatgpt.com'])
    expect(cell(rows(app)[0]!, 'permission')).toBe('Can change the shopping list and log cooks, in Home')
    expect(cell(rows(app)[1]!, 'permission')).toBe('Read only, in a household you left')
    expect(rows(app)[0]!.querySelector('[data-connection-name], [data-connection-allowed]')).toBeNull()
    expect(menuButton(section(app), 'More for claude.ai')).not.toBeNull()
  })

  it('shows the connector address as text with a copy button, and keeps how to connect behind the info button', async () => {
    const copied: string[] = []
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText: async (value: string) => void copied.push(value) } })
    const app = await open()

    expect(text(hook(app, 'address'))).toBe(`${window.location.origin}/mcp`)
    click(hook(app, 'copy'))
    await vi.waitFor(() => expect(copied).toEqual([`${window.location.origin}/mcp`]))
    expect(text(section(app))).not.toContain('add a custom connector')
    click(hook(app, 'about'))
    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')).not.toBeNull())
    expect(text(document.body.querySelector('[data-info-content]'))).toContain('In Claude, add a custom connector with this address, then sign in.')
    expect(text(document.body.querySelector('[data-info-content]'))).toContain('go by its address')
  })

  it('says nothing when no app is connected', async () => {
    connections = []
    const app = await open()

    expect(rows(app)).toEqual([])
    expect(text(section(app))).not.toContain('No app is connected')
  })

  it('asks before ending a connection, names who stops working, and removes the row once it is ended', async () => {
    const app = await open()

    await end(app, 'claude.ai')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    expect(text(dialog()!.querySelector('[data-connection-end-confirm]'))).toBe('claude.ai stops working at once.')
    expect(sent).toEqual([])
    click(inDialog('end-yes'))

    await vi.waitFor(() => expect(rows(app).map((r) => cell(r, 'host'))).toEqual(['chatgpt.com']))
    expect(sent).toEqual(['DELETE claude'])
    expect(text(hook(app, 'announcement'))).toBe('The connection with claude.ai is ended. It no longer works.')
    await vi.waitFor(() => expect(dialog()).toBeNull())
  })

  it('ends nothing when the question is cancelled', async () => {
    const app = await open()

    await end(app, 'claude.ai')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(inDialog('end-cancel'))

    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(sent).toEqual([])
    expect(rows(app)).toHaveLength(2)
  })
})
