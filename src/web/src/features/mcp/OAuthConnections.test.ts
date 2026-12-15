import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { OAuthConnectionDetail } from '@/api'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const claude = '7d6b0b1e-0000-4000-8000-0000000000a1'
const chatgpt = '7d6b0b1e-0000-4000-8000-0000000000a2'

type Answer = (request: Request) => Response | Promise<Response>

let connections: OAuthConnectionDetail[]
let sent: string[]
let browser: ReturnType<typeof stubPasskeyBrowser>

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
  browser.restore()
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('the Connections section on the account page', () => {
  it('lists each connection by the client’s host, what it calls itself, the household, what it may do and when it was allowed', async () => {
    const app = await open()

    expect(section(app).querySelector('h2')!.textContent).toBe('Connections')
    expect(rows(app).map((r) => cell(r, 'host'))).toEqual(['claude.ai', 'chatgpt.com'])
    expect(cell(rows(app)[0]!, 'name')).toBe('Calls itself Claude')
    expect(cell(rows(app)[0]!, 'household')).toBe('In Home')
    expect(cell(rows(app)[0]!, 'permission')).toBe('Can change the shopping list and log cooks')
    expect(cell(rows(app)[0]!, 'allowed')).toBe('Allowed on 15 December 2026')
    expect(cell(rows(app)[1]!, 'household')).toBe('In a household you left')
    expect(cell(rows(app)[1]!, 'permission')).toBe('Read only')
  })

  it('tells how to connect by signing in, with the address to paste into Claude’s custom connector dialog', async () => {
    const app = await open()

    expect(text(hook(app, 'sign-in')!.querySelector('h3'))).toBe('Connect by signing in')
    expect((hook(app, 'address') as HTMLInputElement).value).toBe(`${window.location.origin}/mcp`)
  })

  it('says so when no app is connected', async () => {
    connections = []
    const app = await open()

    expect(text(hook(app, 'none'))).toBe('No app is connected.')
    expect(rows(app)).toEqual([])
  })

  it('asks before ending a connection, names who stops working, and removes the row once it is ended', async () => {
    const app = await open()

    click(rows(app)[0]!.querySelector('[data-connection-end]'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    expect(text(dialog()!.querySelector('[data-connection-end-confirm]'))).toBe('claude.ai stops working at once.')
    expect(sent).toEqual([])
    click(inDialog('end-yes'))

    await vi.waitFor(() => expect(rows(app).map((r) => cell(r, 'host'))).toEqual(['chatgpt.com']))
    expect(sent).toEqual(['DELETE claude'])
    expect(text(hook(app, 'announcement'))).toBe('The connection with claude.ai is ended. It no longer works.')
  })

  it('ends nothing when the question is cancelled', async () => {
    const app = await open()

    click(rows(app)[0]!.querySelector('[data-connection-end]'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(inDialog('end-cancel'))

    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(sent).toEqual([])
    expect(rows(app)).toHaveLength(2)
  })
})
