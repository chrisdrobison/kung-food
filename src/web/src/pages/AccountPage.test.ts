import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { EaterDetail } from '@/api'
import { closePanel, findOpener, findPanel, findPanelFrame, openPanel } from '@/test/accountPage'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { clickElement, readText } from '@/test/queries'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const sam = '7d6b0b1e-0000-4000-8000-000000000001'
const casey = '7d6b0b1e-0000-4000-8000-000000000002'
const robin = '7d6b0b1e-0000-4000-8000-000000000003'

type Answer = (request: Request) => Response | Promise<Response>

const makeEater = (id: string, name: string, foods: EaterDetail['foods'] = []): EaterDetail => ({ id, name, hasLogin: id === sam, dietaryFlags: [], foods })
const sesame = { food: 'sesame', name: 'Sesame', kind: 'Allergy' as const }
const cilantro = { food: 'cilantro', name: 'Cilantro', kind: 'Avoids' as const }

let browser: ReturnType<typeof stubPasskeyBrowser>
const mounted: { unmount: () => void; stop: () => void }[] = []

const buildRoutes = (extra: Record<string, Answer> = {}): Record<string, Answer> => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/auth/providers': () => Response.json({ google: true }),
  'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
  'GET /api/households': () => Response.json([{ ...household, name: 'Maple Street', role: 'Owner' }]),
  [`GET ${base}/eaters`]: () => Response.json([makeEater(sam, 'Sam'), makeEater(casey, 'Casey', [sesame]), makeEater(robin, 'Robin', [cilantro, sesame])]),
  [`GET ${base}/storage`]: () => Response.json({ bytes: 222_298_112, quotaBytes: 1_073_741_824 }),
  [`GET ${base}/model-usage`]: () => Response.json({ modelConfigured: true, budgetSpent: false, serverPaused: false, spentUsd: 0.7, capUsd: 5, calls: 3, resetsAt: '2027-01-01T00:00:00Z' }),
  [`GET ${base}/access-tokens`]: () => Response.json([]),
  'GET /api/oauth/connections': () => Response.json([]),
  [`GET ${base}/invitations`]: () => Response.json([]),
  [`GET ${base}/archive-restores`]: () => Response.json([]),
  ...extra,
})

async function open(path = '/account', extra: Record<string, Answer> = {}) {
  const app = await mountRoutedApp(path, buildRoutes(extra), true)
  mounted.push(app)
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const findPerson = (app: Mounted, id: string) => findOpener(app, `person:${id}`)!
const readValue = (app: Mounted, row: string) => readText(app.root.querySelector(`[data-account-row="${row}"] [data-row-value]`))
const setOffline = () => vi.stubGlobal('navigator', { ...navigator, onLine: false })

async function openLoaded(path = '/account', extra: Record<string, Answer> = {}) {
  const app = await open(path, extra)
  await vi.waitFor(() => expect(app.root.querySelector('[data-eater]')).not.toBeNull())
  return app
}

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  mounted.splice(0).forEach((app) => (app.stop(), app.unmount()))
  vi.unstubAllGlobals()
  browser.restore()
})

describe('account page', () => {
  it('has the header, the people, the two groups of rows and the delete buttons in that order, with no filled button', async () => {
    const app = await openLoaded()
    const header = app.root.querySelector('main header')!

    expect(header.querySelector('h1')?.textContent).toBe('Account')
    expect(header.textContent).toContain('Cook, cook@example.com')
    expect(header.textContent).toContain('Sign out')
    expect([...app.root.querySelectorAll('main h2')].map((h) => h.textContent)).toEqual(['Who you cook for', 'Your home', 'You'])
    await vi.waitFor(() => expect(app.root.querySelector('[data-delete-household]')).not.toBeNull())
    const foot = [...app.root.querySelectorAll('[data-delete-household] button, [data-delete-account] button')].map((b) => b.textContent?.trim())
    expect(foot).toEqual(['Delete household', 'Delete account'])
    expect(app.root.textContent).not.toContain('What you made stays with your households.')
    expect(app.root.querySelectorAll('main button[class~="bg-primary"], main a[class~="bg-primary"]')).toHaveLength(0)
  })

  it('says of each person what they do not eat, and names them and it on their button', async () => {
    const app = await openLoaded()

    const read = (id: string) => [...findPerson(app, id).querySelectorAll('[data-eater-foods-summary] > span')].map(readText)
    expect(read(sam)).toEqual(['Eats everything'])
    expect(read(casey)).toEqual(['Allergic to sesame'])
    expect(read(robin)).toEqual(['Allergic to sesame', 'Does not eat cilantro'])
    expect(findPerson(app, robin).getAttribute('aria-label')).toBe('Robin, allergic to sesame, does not eat cilantro')
  })

  it('shows each row with its value', async () => {
    const app = await openLoaded()

    await vi.waitFor(() => expect(readValue(app, 'storage')).toBe('212 MB of 1 GB'))
    await vi.waitFor(() => expect(readValue(app, 'usage')).toBe('$0.70 of $5.00'))
    await vi.waitFor(() => expect(readValue(app, 'apps')).toBe('None'))
    expect(readValue(app, 'household')).toBe('Maple Street')
    expect(readValue(app, 'data')).toBe('Download or bring in')
    expect(readValue(app, 'sign-in')).toBe('Passkey')
    expect([...app.root.querySelectorAll('[data-account-row="theme"] label')].map(readText)).toEqual(['System', 'Light', 'Dark'])
    expect(app.root.querySelectorAll('[data-account-row="storage"] [data-account-opens], [data-account-row="usage"] [data-account-opens]')).toHaveLength(0)
  })

  it('opens a panel for a person, marks them, and puts focus back on them when it closes', async () => {
    const app = await openLoaded()

    const panel = await openPanel(app, `person:${casey}`)

    expect(findPanelFrame()!.querySelector('h2')?.textContent).toBe('Casey')
    expect(panel.querySelector<HTMLInputElement>('input[data-eater-name-input]')!.value).toBe('Casey')
    expect(panel.querySelector('[data-eater-food]')?.textContent).toContain('Sesame')
    expect(findPerson(app, casey).getAttribute('aria-expanded')).toBe('true')
    expect(findPerson(app, casey).className).toContain('bg-accent-soft')
    expect(findPerson(app, robin).getAttribute('aria-expanded')).toBe('false')

    await closePanel()
    await vi.waitFor(() => expect(document.activeElement).toBe(findPerson(app, casey)))
    expect(findPerson(app, casey).getAttribute('aria-expanded')).toBe('false')
  })

  it('shows the other person in the one panel when they are pressed beside the page, with nothing of the first', async () => {
    const app = await openLoaded()
    await openPanel(app, `person:${casey}`)

    findPerson(app, robin).focus()
    clickElement(findPerson(app, robin))
    await vi.waitFor(() => expect(findPanel()?.getAttribute('data-panel')).toBe(`person:${robin}`))

    expect(document.body.querySelectorAll('[role="dialog"]')).toHaveLength(1)
    expect(findPanelFrame()!.querySelector('h2')?.textContent).toBe('Robin')
    expect(findPanelFrame()!.textContent).not.toContain('Casey')
    expect(findPanel()!.querySelector<HTMLInputElement>('input[data-eater-name-input]')!.value).toBe('Robin')
    expect(document.activeElement).toBe(findPerson(app, robin))
    await closePanel()
    await vi.waitFor(() => expect(document.activeElement).toBe(findPerson(app, robin)))
  })

  it('moves from a person to a row in the same panel', async () => {
    const app = await openLoaded()
    await openPanel(app, `person:${casey}`)

    await openPanel(app, 'data')

    expect(document.body.querySelectorAll('[role="dialog"]')).toHaveLength(1)
    expect(findPanelFrame()!.querySelector('h2')?.textContent).toBe('Your data')
    expect(findPerson(app, casey).getAttribute('aria-expanded')).toBe('false')
    await closePanel()
    await vi.waitFor(() => expect(document.activeElement).toBe(findOpener(app, 'data')))
  })

  it('opens every panel with no connection, with its changes off and the reason', async () => {
    const app = await openLoaded()
    setOffline()
    window.dispatchEvent(new Event('offline'))

    const reasons: Record<string, string> = {
      [`person:${casey}`]: 'Changing who eats here needs a connection.',
      add: 'Changing who eats here needs a connection.',
      household: 'Changing the household needs a connection.',
      data: 'Downloading and bringing in an archive need a connection.',
      'sign-in': 'Changing needs a connection.',
      apps: 'need a connection.',
    }
    for (const [key, reason] of Object.entries(reasons)) {
      const panel = await openPanel(app, key)
      await vi.waitFor(() => expect(readText(panel)).toContain(reason))
      const on = [...panel.querySelectorAll<HTMLInputElement | HTMLButtonElement>('input:not([readonly]), button')].filter(
        (control) => !control.disabled && !control.matches('[data-info], [data-connections-copy], [data-mcp-token-open]'),
      )
      expect(on.map((control) => `${key}: ${control.getAttribute('aria-label') ?? control.textContent}`)).toEqual([])
    }
  })

  it('says a list could not be read in its row and its panel, and the rest of the page works', async () => {
    const app = await openLoaded('/account', {
      [`GET ${base}/access-tokens`]: () => Response.error(),
      [`GET ${base}/storage`]: () => Response.error(),
    })

    await vi.waitFor(() => expect(readValue(app, 'apps')).toBe('Could not load'))
    expect(readValue(app, 'storage')).toBe('Could not load')
    expect(readValue(app, 'household')).toBe('Maple Street')
    const panel = await openPanel(app, 'apps')
    expect(panel.querySelector('[data-mcp-load-failed]')).not.toBeNull()
    expect(panel.querySelector('[data-mcp-retry]')).not.toBeNull()
  })

  it('says a value is loading while the server has not answered, and that it needs a connection when offline', async () => {
    const never = () => new Promise<Response>(() => undefined)
    const app = await openLoaded('/account', { [`GET ${base}/storage`]: never, [`GET ${base}/model-usage`]: never })

    expect(readValue(app, 'storage')).toBe('Loading…')
    setOffline()
    window.dispatchEvent(new Event('offline'))
    await vi.waitFor(() => expect(readValue(app, 'storage')).toBe('Needs a connection'))
    expect(readValue(app, 'usage')).toBe('Needs a connection')
  })

  it('offers no way back for a suspended household, and one on a phone otherwise', async () => {
    stubViewport(390)
    const app = await openLoaded()
    expect(app.root.querySelector('main header a[aria-label="Tonight"]')?.getAttribute('href')).toBe('/')
    expect(app.root.querySelector('main header')!.textContent).not.toContain('Cook, cook@example.com')
    expect(app.root.querySelector('main header')!.textContent).toContain('cook@example.com')

    const suspended = await open('/account', { 'GET /api/households': () => Response.json([{ ...household, suspended: true }]) })
    await vi.waitFor(() => expect(suspended.root.querySelector('[data-account-row="household"]')).not.toBeNull())
    await vi.waitFor(() => expect(suspended.root.querySelector('main header a[aria-label="Tonight"]')).toBeNull())
  })

  it('says Google is linked after coming back from linking, and not again on a reload', async () => {
    const app = await open('/account?linked=google', {
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [{ provider: 'google', subject: 'sub-1', linkedAt: '2026-12-07T10:00:00Z' }] }),
    })

    await vi.waitFor(() => expect(readToasts()).toEqual(['Google is linked.']))
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/account'))
  })

  it('does not claim a link that did not happen', async () => {
    await open('/account?linked=google')
    expect(readToasts()).toEqual([])
  })

  it('says why linking was refused', async () => {
    await open('/account?problem=external-login-taken')

    await expectToast('already linked to another Kung Food account')
  })

  it('ignores a problem it does not know', async () => {
    await open('/account?problem=whatever')
    expect(readToasts()).toEqual([])
  })

  it('is reachable from the account row in the sidebar', async () => {
    const app = await open('/recipes')
    expect(app.root.querySelector('nav a[href="/account"]')?.textContent).toContain('Cook')
  })

  it('needs a signed-in session', async () => {
    const app = await mountRoutedApp('/account?problem=external-login-taken')
    mounted.push(app)
    expect(app.where().name).toBe('sign-in')
  })
})

describe('the account page when something cannot be read', () => {
  it('works as usual when only the sign-in methods could not be read', async () => {
    const app = await openLoaded('/account', { 'GET /api/auth/sign-in-methods': () => Response.error() })
    await vi.waitFor(() => expect(readValue(app, 'sign-in')).toBe('Could not load'))

    const person = await openPanel(app, `person:${robin}`)
    expect(person.querySelector<HTMLInputElement>('[data-eater-name-input]')!.disabled).toBe(false)
    expect(person.querySelector<HTMLButtonElement>('[data-eater-food-remove]')!.disabled).toBe(false)
    expect(person.querySelector('input[type="search"]')).not.toBeNull()
    const home = await openPanel(app, 'household')
    await vi.waitFor(() => expect(home.querySelector<HTMLInputElement>('[data-household-name-input]')?.disabled).toBe(false))
    const data = await openPanel(app, 'data')
    expect(data.querySelector('a[data-download-everything]')).not.toBeNull()
    expect(data.querySelector('[data-your-data-offline]')).toBeNull()
    expect(app.root.querySelector<HTMLButtonElement>('[data-delete-account-open]')!.disabled).toBe(false)
    expect(app.root.querySelector<HTMLButtonElement>('[data-delete-household-open]')!.disabled).toBe(false)
  })

  it('offers Try again in the household panel when the household could not be read', async () => {
    let up = false
    const app = await open('/account', {
      'GET /api/households': () => (up ? Response.json([{ ...household, name: 'Maple Street', role: 'Owner' }]) : Response.error()),
    })
    await vi.waitFor(() => expect(readValue(app, 'household')).toBe('Could not load'))
    await openPanel(app, 'household')
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-household-retry]')).not.toBeNull())

    up = true
    clickElement(findPanel()!.querySelector('[data-household-retry]'))

    await vi.waitFor(() => expect(readValue(app, 'household')).toBe('Maple Street'))
  })

  it('reads everything it could not once the connection returns', async () => {
    let up = false
    const whenUp = (path: string): [string, Answer] => {
      const answer = buildRoutes()[path]!
      return [path, (request) => (up ? answer(request) : Response.error())]
    }
    const failing = [
      'GET /api/households',
      'GET /api/auth/providers',
      'GET /api/auth/sign-in-methods',
      `GET ${base}/eaters`,
      `GET ${base}/storage`,
      `GET ${base}/model-usage`,
      `GET ${base}/access-tokens`,
      'GET /api/oauth/connections',
    ]
    const app = await open('/account', Object.fromEntries(failing.map(whenUp)))
    await vi.waitFor(() => expect(readValue(app, 'sign-in')).toBe('Could not load'))
    setOffline()
    window.dispatchEvent(new Event('offline'))
    await app.settle()

    up = true
    vi.stubGlobal('navigator', { ...navigator, onLine: true })
    window.dispatchEvent(new Event('online'))

    await vi.waitFor(() => expect(readValue(app, 'household')).toBe('Maple Street'))
    await vi.waitFor(() => expect(readValue(app, 'sign-in')).toBe('Passkey'))
    await vi.waitFor(() => expect(readValue(app, 'apps')).toBe('None'))
    expect(readValue(app, 'storage')).toContain('of 1 GB')
    expect(readValue(app, 'usage')).toBe('$0.70 of $5.00')
    expect(app.root.querySelector('[data-eater]')).not.toBeNull()
    const signIn = await openPanel(app, 'sign-in')
    await vi.waitFor(() => expect(signIn.textContent).toContain('Link Google'))
  })

  it('reads the invitations of the open panel once the connection returns', async () => {
    const app = await openLoaded('/account', { [`GET ${base}/invitations`]: () => Response.json([{ id: 'i1', createdBy: cook.id, expiresAt: '2026-12-21T10:00:00Z' }]) })
    setOffline()
    window.dispatchEvent(new Event('offline'))
    const panel = await openPanel(app, 'household')

    vi.stubGlobal('navigator', { ...navigator, onLine: true })
    window.dispatchEvent(new Event('online'))

    await vi.waitFor(() => expect(panel.querySelector('[data-invitation]')).not.toBeNull())
  })

  it('finds the running archive restore once the connection returns', async () => {
    let up = false
    const running = { id: 'r1', state: 'Running', startedAt: '2026-12-10T10:00:00Z', recipesTotal: 3, recipesDone: 1, fileName: 'kung-food.zip', summary: null }
    const app = await openLoaded('/account', {
      [`GET ${base}/archive-restores`]: () => (up ? Response.json([running]) : Response.error()),
      [`GET ${base}/archive-restores/r1`]: () => Response.json(running),
    })
    setOffline()
    window.dispatchEvent(new Event('offline'))
    const panel = await openPanel(app, 'data')

    up = true
    vi.stubGlobal('navigator', { ...navigator, onLine: true })
    window.dispatchEvent(new Event('online'))

    await vi.waitFor(() => expect(panel.querySelector('[data-archive-progress]')).not.toBeNull())
  })
})

describe('the account page offline, on reconnect and between panels', () => {
  it('turns Delete account and Delete household off with no connection', async () => {
    const app = await openLoaded()
    const buttons = () => ['account', 'household'].map((what) => app.root.querySelector<HTMLButtonElement>(`[data-delete-${what}-open]`)!.disabled)
    await vi.waitFor(() => expect(app.root.querySelector('[data-delete-household-open]')).not.toBeNull())
    expect(buttons()).toEqual([false, false])

    setOffline()
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(buttons()).toEqual([true, true]))
  })

  it('offers Link Google in the open panel once the connection returns', async () => {
    let up = false
    const app = await openLoaded('/account', { 'GET /api/auth/providers': () => (up ? Response.json({ google: true }) : Response.error()) })
    setOffline()
    window.dispatchEvent(new Event('offline'))
    const panel = await openPanel(app, 'sign-in')
    await vi.waitFor(() => expect(panel.textContent).toContain('Not set up on this server'))

    up = true
    vi.stubGlobal('navigator', { ...navigator, onLine: true })
    window.dispatchEvent(new Event('online'))

    await vi.waitFor(() => expect(panel.textContent).toContain('Link Google'))
  })

  it('starts the next person’s panel at the top', async () => {
    const app = await openLoaded()
    const panel = await openPanel(app, `person:${robin}`)
    const scroller = panel.closest<HTMLElement>('[data-slot="body"]')!
    let top = 400
    Object.defineProperty(scroller, 'scrollTop', { get: () => top, set: (value: number) => (top = value), configurable: true })

    await openPanel(app, `person:${casey}`)

    expect(top).toBe(0)
  })
})
