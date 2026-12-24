import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { EaterDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household } from '@/test/recipeFakes'
import { findOpener, findPanel, openPanel } from '@/test/accountPage'
import { clickElement, readText } from '@/test/queries'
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
let mounted: { unmount: () => void; stop: () => void }[] = []

async function open(households: object[] = [own, joined], path = '/account', extra: Record<string, () => Response | Promise<Response>> = {}) {
  const app = await mountRoutedApp(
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
      ...Object.fromEntries(
        [ownId, joinedId].flatMap((id) => [
          [`GET /api/households/${id}/access-tokens`, () => Response.json([])],
          [`GET /api/households/${id}/storage`, () => Response.json({ bytes: id === ownId ? 1_048_576 : 2_097_152, quotaBytes: null })],
          [
            `GET /api/households/${id}/model-usage`,
            () => Response.json({ modelConfigured: true, budgetSpent: false, serverPaused: false, spentUsd: id === ownId ? 1 : 2, capUsd: 5, calls: 1, resetsAt: '2027-01-01T00:00:00Z' }),
          ],
          [`GET /api/households/${id}/invitations`, () => Response.json([])],
        ]),
      ),
      'GET /api/oauth/connections': () => Response.json([]),
      ...extra,
    },
    true,
  )
  mounted.push(app)
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const readValue = (app: Mounted, row: string) => readText(app.root.querySelector(`[data-account-row="${row}"] [data-row-value]`))
const nameShown = (app: Mounted) => readValue(app, 'household')
const chooser = () => findPanel()?.querySelector<HTMLElement>('[data-household-choose]') ?? null
const findChoices = () => [...chooser()!.querySelectorAll<HTMLButtonElement>('[role="radio"]')]
const choose = (id: string) => clickElement(chooser()!.querySelector(`[data-value="${id}"]`))

async function openChooser(households?: object[], extra?: Record<string, () => Response | Promise<Response>>) {
  const app = await open(households, '/account', extra)
  await openPanel(app, 'household')
  await vi.waitFor(() => expect(chooser()).not.toBeNull())
  return app
}

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  mounted.splice(0).forEach((app) => (app.stop(), app.unmount()))
  browser.restore()
})

describe('choosing the household, on the account page', () => {
  it('shows a member of one household no chooser', async () => {
    const app = await open([own])
    await openPanel(app, 'household')

    await vi.waitFor(() => expect(nameShown(app)).toBe('Casey household'))
    expect(chooser()).toBeNull()
  })

  it('offers a member of two one row for each and lets them switch, announcing it', async () => {
    const app = await openChooser()
    const start = nameShown(app)
    const other = start === own.name ? joined : own

    expect(findChoices().map(readText).sort()).toEqual([joined.name, own.name])
    expect(chooser()!.getAttribute('aria-label')).toBe('Switch household')
    choose(other.id)

    await vi.waitFor(() => expect(nameShown(app)).toBe(other.name))
    expect(chooser()!.querySelector('[aria-checked="true"]')!.getAttribute('data-value')).toBe(other.id)
    expect(readText(findPanel()!.querySelector('[data-household-announcement]'))).toBe(`You are now in ${other.name}.`)
  })

  it('reads the people, the tokens, the storage and the usage again for the chosen household', async () => {
    const app = await openChooser([own, joined], {})
    choose(ownId)
    await vi.waitFor(() => expect(readValue(app, 'storage')).toBe('1 MB'))
    app.requests.length = 0

    choose(joinedId)

    await vi.waitFor(() => expect(readValue(app, 'storage')).toBe('2 MB'))
    expect(readValue(app, 'usage')).toBe('$2.00 of $5.00')
    await vi.waitFor(() => expect(app.root.textContent).toContain('Alex Jr'))
    expect(app.root.textContent).not.toContain('Casey Jr')
    const paths = app.requests.map((r) => new URL(r.url).pathname)
    expect(paths).toEqual(expect.arrayContaining(['eaters', 'access-tokens', 'storage', 'model-usage'].map((part) => `/api/households/${joinedId}/${part}`)))
    expect(paths).not.toContain('/api/oauth/connections')
  })

  it('never shows an answer for the household before the switch', async () => {
    let late = () => {}
    const app = await openChooser([own, joined], {
      [`GET /api/households/${ownId}/storage`]: () =>
        new Promise<Response>((answer) => (late = () => answer(Response.json({ bytes: 1_048_576, quotaBytes: null })))),
    })
    choose(ownId)
    await vi.waitFor(() => expect(nameShown(app)).toBe(own.name))
    choose(joinedId)
    await vi.waitFor(() => expect(readValue(app, 'storage')).toBe('2 MB'))

    late()
    await app.settle()

    expect(readValue(app, 'storage')).toBe('2 MB')
  })

  it('drops a token just made', async () => {
    const made = { id: 't9', name: 'Laptop', createdAt: '2026-12-16T10:00:00Z', permissions: [] }
    const app = await openChooser([own, joined], {
      [`POST /api/households/${ownId}/access-tokens`]: () => Response.json({ ...made, secret: 'kf_secret' }, { status: 201 }),
    })
    choose(ownId)
    await vi.waitFor(() => expect(nameShown(app)).toBe(own.name))
    await openPanel(app, 'apps')
    clickElement(findPanel()!.querySelector('[data-mcp-token-open]'))
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-mcp-make-open]')).not.toBeNull())
    clickElement(findPanel()!.querySelector('[data-mcp-make-open]'))
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-mcp-name]')).not.toBeNull())
    app.type(findPanel()!.querySelector<HTMLInputElement>('[data-mcp-name]')!, 'Laptop')
    clickElement(document.body.querySelector('[data-mcp-make-button]'))
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-mcp-token]')).not.toBeNull())

    await openPanel(app, 'household')
    choose(joinedId)
    await vi.waitFor(() => expect(nameShown(app)).toBe(joined.name))
    await openPanel(app, 'apps')

    expect(findPanel()!.querySelector('[data-mcp-token]')).toBeNull()
  })

  it('closes a person’s panel when the household changes under it', async () => {
    const app = await open([own, joined])
    await vi.waitFor(() => expect(findOpener(app, 'person:e1') ?? findOpener(app, 'person:e2')).not.toBeNull())
    const id = findOpener(app, 'person:e1') ? 'e1' : 'e2'
    await openPanel(app, `person:${id}`)

    await useHouseholdStore().choose(id === 'e1' ? joinedId : ownId)

    await vi.waitFor(() => expect(findPanel()).toBeNull())
  })

  it('is still the chosen household when the app is opened again', async () => {
    const first = await openChooser()
    choose(ownId)
    await vi.waitFor(() => expect(nameShown(first)).toBe(own.name))
    first.stop()
    first.unmount()
    mounted = []

    const again = await open()
    await vi.waitFor(() => expect(nameShown(again)).toBe(own.name))
  })

  it('falls back to a household the account is in when the chosen one is gone', async () => {
    const first = await openChooser()
    choose(joinedId)
    await vi.waitFor(() => expect(nameShown(first)).toBe(joined.name))
    first.stop()
    first.unmount()
    mounted = []

    const again = await open([own])
    await vi.waitFor(() => expect(nameShown(again)).toBe(own.name))
    await openPanel(again, 'household')

    expect(chooser()).toBeNull()
  })

  it('has a suspended household off in the chooser with the admin’s sentence', async () => {
    const sentence = "This household is suspended by the server's admin."
    const app = await openChooser([own, { ...joined, suspended: true }])

    const option = findChoices().find((choice) => choice.getAttribute('data-value') === joinedId)!
    expect(option.disabled).toBe(true)
    expect(readText(option)).toBe(`${joined.name}: ${sentence}`)
    expect(nameShown(app)).toBe(own.name)
  })

  it('lets the other household be chosen when the one in use has been suspended', async () => {
    const app = await openChooser([{ ...own, suspended: true }, joined, { ...own, id: 'third', name: 'Cabin' }])

    expect(nameShown(app)).not.toBe(own.name)
    const other = nameShown(app) === joined.name ? 'third' : joinedId
    expect(chooser()!.querySelector<HTMLButtonElement>(`[data-value="${other}"]`)!.disabled).toBe(false)
  })
})

describe('a household suspended by the server’s admin', () => {
  it('shows its sentence in place of the app, with the account link still there, when it is the only household', async () => {
    const app = await open([{ ...own, suspended: true }], '/recipes')

    await vi.waitFor(() => expect(app.root.querySelector('[data-household-suspended]')).not.toBeNull())

    expect(app.root.querySelector('[data-household-suspended]')?.textContent?.trim()).toBe("This household is suspended by the server's admin.")
    expect(app.root.querySelector('a[href="/account"]')).not.toBeNull()
  })

  it('opens the household that is not suspended and shows the app', async () => {
    const app = await open([{ ...own, suspended: true }, joined], '/recipes')

    await vi.waitFor(() => expect(app.requests.some((r) => new URL(r.url).pathname === `/api/households/${joinedId}/recipes`)).toBe(true))

    expect(app.root.querySelector('[data-household-suspended]')).toBeNull()
  })
})
