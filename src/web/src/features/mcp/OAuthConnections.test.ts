import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { OAuthConnectionDetail } from '@/api'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household } from '@/test/recipeFakes'
import { findAsk, findPanel, openPanel } from '@/test/accountPage'
import { stubViewport } from '@/test/viewport'
import { clickElement, readText } from '@/test/queries'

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
  const app = await mountRoutedApp('/account', { [`GET /api/households/${household.id}/access-tokens`]: () => Response.json([]), ...answers }, true)
  mounted = app
  await openPanel(app, 'apps')
  await vi.waitFor(() => expect(section().getAttribute('data-state')).not.toBe('loading'))
  return app
}

const section = () => findPanel()!.querySelector<HTMLElement>('[data-connections]')!
const hook = (name: string) => findPanel()!.querySelector<HTMLElement>(`[data-connections-${name}]`)
const findAllRows = () => [...section().querySelectorAll<HTMLElement>('[data-connection]')]
const cell = (row: Element, name: string) => readText(row.querySelector(`[data-connection-${name}]`))
const inDialog = (name: string) => findAsk()!.querySelector<HTMLButtonElement>(`[data-connection-${name}]`)!
const readRowValue = (app: { root: HTMLElement }) => readText(app.root.querySelector('[data-account-row="apps"] [data-row-value]'))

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

async function end(at = 0) {
  clickElement(findAllRows()[at]!.querySelector('[data-connection-end]'))
  await vi.waitFor(() => expect(findAsk()).not.toBeNull())
}

describe('the connected apps, on the account page', () => {
  it('lists each connection by the app its address proves, with what it may do and the household, and an End named for it', async () => {
    connections = [...connections, { ...connections[0]!, id: 'x', clientHost: 'kitchen.example.com', clientName: 'Claude' }]
    await open()

    expect(findAllRows().map((r) => cell(r, 'host'))).toEqual(['Claude', 'ChatGPT', 'kitchen.example.com'])
    expect(cell(findAllRows()[0]!, 'permission')).toBe('Can change the shopping list and log cooks, in Home')
    expect(cell(findAllRows()[1]!, 'permission')).toBe('Read only, in a household you left')
    expect(findAllRows()[0]!.querySelector('[data-connection-end]')!.getAttribute('aria-label')).toBe('End the connection with Claude')
  })

  it('says in three steps how to connect and gives the address with Copy', async () => {
    const copied: string[] = []
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText: async (value: string) => void copied.push(value) } })
    await open()

    expect(readText(findPanel())).toContain('Connect Claude or ChatGPT')
    expect([...findPanel()!.querySelectorAll('ol li')].map(readText)).toEqual([
      'Copy the address below.',
      'Add it as a connector in the app’s settings.',
      'Sign in to Kung Food when it asks.',
    ])
    expect((hook('address') as HTMLInputElement).value).toBe(`${window.location.origin}/mcp`)
    clickElement(hook('copy'))
    await vi.waitFor(() => expect(copied).toEqual([`${window.location.origin}/mcp`]))
    clickElement(hook('about'))
    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')).not.toBeNull())
    expect(readText(document.body.querySelector('[data-info-content]'))).toContain('until you end the connection')
  })

  it('says nothing when no app is connected, and the row says None', async () => {
    connections = []
    const app = await open()

    expect(findAllRows()).toEqual([])
    expect(readRowValue(app)).toBe('None')
  })

  it('asks before ending a connection, names what stops working, and removes it from the panel and the row', async () => {
    const app = await open()
    expect(readRowValue(app)).toBe('Claude and ChatGPT')

    await end()
    expect(readText(findAsk()!.querySelector('[data-connection-end-confirm]'))).toBe('Claude stops working at once.')
    expect(sent).toEqual([])
    clickElement(inDialog('end-yes'))

    await vi.waitFor(() => expect(findAllRows().map((r) => cell(r, 'host'))).toEqual(['ChatGPT']))
    expect(sent).toEqual(['DELETE claude'])
    expect(readRowValue(app)).toBe('ChatGPT')
    expect(readText(hook('announcement'))).toBe('The connection with Claude is ended. It no longer works.')
    await vi.waitFor(() => expect(findAsk()).toBeNull())
  })

  it('ends nothing when the question is cancelled', async () => {
    await open()

    await end()
    clickElement(inDialog('end-cancel'))

    await vi.waitFor(() => expect(findAsk()).toBeNull())
    expect(sent).toEqual([])
    expect(findAllRows()).toHaveLength(2)
  })

  it('says the connections could not be read, and tries again', async () => {
    let fail = true
    const app = await open({ 'GET /api/oauth/connections': () => (fail ? Response.error() : Response.json(connections)) })
    expect(section().getAttribute('data-state')).toBe('failed')
    expect(readRowValue(app)).toBe('Could not load')

    fail = false
    clickElement(hook('retry'))

    await vi.waitFor(() => expect(findAllRows()).toHaveLength(2))
  })
})

describe('focus after a connection is ended', () => {
  it('lands on the next End, and after the last one on Copy', async () => {
    connections = connections.slice(0, 2)
    await open({
      [`DELETE /api/oauth/connections/${chatgpt}`]: () => {
        connections = connections.filter((c) => c.id !== chatgpt)
        return new Response(null, { status: 204 })
      },
    })

    await end(0)
    inDialog('end-yes').click()
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(1))
    await vi.waitFor(() => expect(document.activeElement).toBe(findAllRows()[0]!.querySelector('[data-connection-end]')))

    await end(0)
    inDialog('end-yes').click()
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(0))
    await vi.waitFor(() => expect(document.activeElement).toBe(hook('copy')))
  })
})
