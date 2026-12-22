import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { EaterDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const ownId = '11111111-0000-4000-8000-00000000000a'
const joinedId = '11111111-0000-4000-8000-00000000000b'
const own = { ...household, id: ownId, name: 'Casey household', role: 'Owner' }
const joined = { ...household, id: joinedId, name: 'Alex household', role: 'Member' }

const makeEater = (id: string, name: string): EaterDetail => ({ id, name, hasLogin: false, dietaryFlags: [], foods: [] })
const eaters: Record<string, EaterDetail[]> = {
  [ownId]: [makeEater('e1', 'Casey Jr')],
  [joinedId]: [makeEater('e2', 'Alex Jr')],
}

let browser: ReturnType<typeof stubPasskeyBrowser>

const open = (households: object[] = [own, joined], path = '/account') =>
  mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/households': () => Response.json(households),
      [`GET /api/households/${ownId}/eaters`]: () => Response.json(eaters[ownId]),
      [`GET /api/households/${joinedId}/eaters`]: () => Response.json(eaters[joinedId]),
      [`GET /api/households/${ownId}/recipes`]: () => Response.json([]),
      [`GET /api/households/${joinedId}/recipes`]: () => Response.json([]),
    },
    true,
  )

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-household]')!
const nameShown = (app: Mounted) => section(app).querySelector('[data-household-name]')?.textContent?.trim()
const chooser = (app: Mounted) => section(app).querySelector<HTMLSelectElement>('[data-household-choose] select')
const shown = (app: Mounted) => app.root.querySelector('[data-household-name]')

async function choose(app: Mounted, id: string) {
  const select = chooser(app)!
  select.value = id
  select.dispatchEvent(new Event('change', { bubbles: true }))
}

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => browser.restore())

describe('choosing the household, on the account page', () => {
  it('shows a member of one household no chooser', async () => {
    const app = await open([own])
    await vi.waitFor(() => expect(shown(app)).not.toBeNull())

    expect(nameShown(app)).toBe('Casey household')
    expect(chooser(app)).toBeNull()
    app.stop()
  })

  it('names the household a member of two is in and lets them switch, announcing it', async () => {
    const app = await open()
    await vi.waitFor(() => expect(chooser(app)).not.toBeNull())
    const start = nameShown(app)
    const other = start === own.name ? joined : own

    expect([...chooser(app)!.options].map((o) => o.text).sort()).toEqual([joined.name, own.name])
    expect(chooser(app)!.labels?.[0]?.textContent).toBe('Switch household')
    expect(chooser(app)!.labels?.[0]?.className).toContain('sr-only')
    expect([...section(app).querySelectorAll('li')].filter((li) => li.textContent?.includes('Switch household'))).toHaveLength(1)
    await choose(app, other.id)

    await vi.waitFor(() => expect(nameShown(app)).toBe(other.name))
    expect(chooser(app)!.value).toBe(other.id)
    expect(section(app).querySelector('[data-household-announcement]')?.textContent).toBe(`You are now in ${other.name}.`)
    app.stop()
  })

  it('shows the eaters of the chosen household and not the other, and the chosen household on every page', async () => {
    const app = await open()
    await vi.waitFor(() => expect(chooser(app)).not.toBeNull())
    await choose(app, joinedId)
    await vi.waitFor(() => expect(nameShown(app)).toBe(joined.name))

    await vi.waitFor(() => expect(app.root.textContent).toContain('Alex Jr'))
    expect(app.root.textContent).not.toContain('Casey Jr')

    app.requests.length = 0
    await app.router.push('/recipes')
    await vi.waitFor(() => expect(app.requests.some((r) => new URL(r.url).pathname === `/api/households/${joinedId}/recipes`)).toBe(true))
    expect(app.requests.some((r) => new URL(r.url).pathname.includes(ownId))).toBe(false)
    app.stop()
  })

  it('closes an open form when the household changes', async () => {
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('[data-eater-add-open]')).not.toBeNull())
    app.root.querySelector<HTMLElement>('[data-eater-add-open]')!.click()
    await vi.waitFor(() => expect(app.root.querySelector('[data-eater-add-name]')).not.toBeNull())
    await vi.waitFor(() => expect(chooser(app)).not.toBeNull())
    const other = nameShown(app) === own.name ? joined : own

    await choose(app, other.id)
    await vi.waitFor(() => expect(app.root.textContent).toContain(eaters[other.id]![0]!.name))

    expect(app.root.querySelector('[data-eater-add-name]')).toBeNull()
    app.stop()
  })

  it('is still the chosen household when the app is opened again', async () => {
    const first = await open()
    await vi.waitFor(() => expect(chooser(first)).not.toBeNull())
    await choose(first, ownId)
    await vi.waitFor(() => expect(nameShown(first)).toBe(own.name))
    first.stop()
    first.unmount()

    const again = await open()
    await vi.waitFor(() => expect(nameShown(again)).toBe(own.name))
    again.stop()
  })

  it('falls back to a household the account is in when the chosen one is gone', async () => {
    const first = await open()
    await vi.waitFor(() => expect(chooser(first)).not.toBeNull())
    await choose(first, joinedId)
    await vi.waitFor(() => expect(nameShown(first)).toBe(joined.name))
    first.stop()
    first.unmount()

    const again = await open([own])
    await vi.waitFor(() => expect(nameShown(again)).toBe(own.name))

    expect(chooser(again)).toBeNull()
    again.stop()
  })

  it('greys a suspended household in the chooser with the admin’s sentence and does not open it', async () => {
    const sentence = "This household is suspended by the server's admin."
    const app = await open([own, { ...joined, suspended: true }])
    await vi.waitFor(() => expect(chooser(app)).not.toBeNull())

    const option = [...chooser(app)!.options].find((o) => o.value === joinedId)!
    expect(option.disabled).toBe(true)
    expect(option.text).toBe(`${joined.name}: ${sentence}`)
    expect(nameShown(app)).toBe(own.name)
    app.stop()
  })
})

describe('a household suspended by the server’s admin', () => {
  it('shows its sentence in place of the app, with the account link still there, when it is the only household', async () => {
    const app = await open([{ ...own, suspended: true }], '/recipes')

    await vi.waitFor(() => expect(app.root.querySelector('[data-household-suspended]')).not.toBeNull())

    expect(app.root.querySelector('[data-household-suspended]')?.textContent?.trim()).toBe("This household is suspended by the server's admin.")
    expect(app.root.querySelector('a[href="/account"]')).not.toBeNull()
    app.stop()
  })

  it('opens the household that is not suspended and shows the app', async () => {
    const app = await open([{ ...own, suspended: true }, joined], '/recipes')

    await vi.waitFor(() => expect(app.requests.some((r) => new URL(r.url).pathname === `/api/households/${joinedId}/recipes`)).toBe(true))

    expect(app.root.querySelector('[data-household-suspended]')).toBeNull()
    app.stop()
  })
})
