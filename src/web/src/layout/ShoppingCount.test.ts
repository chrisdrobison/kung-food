import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ShoppingItemDetail, ShoppingListDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { useLiveStore } from '@/features/live/useLiveStore'
import { clearOffline, writeOffline } from '@/features/offline/offlineStore'
import { writeCopy, writeQueue } from '@/features/shopping/shoppingDevice'
import { cook } from '@/test/authFakes'
import { hubs, resetHubs } from '@/test/liveHubFake'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))

const otherId = '44444444-0000-4000-8000-000000000001'
const base = `/api/households/${householdId}`
const makeItem = (id: string, checked = false): ShoppingItemDetail => ({
  id,
  text: id,
  checked,
  amount: { parts: [], estimate: false },
  contributions: [{ id: `${id}-c`, lineText: id, scale: { numerator: 1, denominator: 1 } }],
})
const makeList = (version: number, ...items: ShoppingItemDetail[]): ShoppingListDetail => ({ aisles: [{ items }], version })
const threeWithOneTicked = makeList(1, makeItem('Lemon', true), makeItem('Flour'), makeItem('Eggs'))

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
let list: ShoppingListDetail

const mounted: Array<{ unmount: () => void; stop: () => void }> = []

async function open(path: string, extra: Answers = {}) {
  const app = await mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/shopping-list`]: () => Response.json(list),
      ...extra,
    },
    true,
  )
  mounted.push(app)
  return app
}

type App = Awaited<ReturnType<typeof open>>
const findShopping = (app: App) => app.root.querySelector<HTMLAnchorElement>('nav a[href="/shopping"]')!
const readCount = (app: App) => findShopping(app).querySelector('[data-nav-count]')?.textContent?.trim()
const wasListRead = (app: App) => app.requests.some((request) => request.url.endsWith('/shopping-list'))
const expectCount = (app: App, count: string | undefined) => vi.waitFor(() => expect(readCount(app)).toBe(count))
const waitForAnswers = async (app: App) => {
  await vi.waitFor(() => expect(wasListRead(app)).toBe(true))
  await new Promise((done) => setTimeout(done, 40))
}

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  resetHubs()
  list = threeWithOneTicked
  stubViewport(1280)
})

afterEach(() => {
  for (const app of mounted.splice(0)) {
    app.unmount()
    app.stop()
  }
  vi.unstubAllGlobals()
})

describe('the count on Shopping in the side bar', () => {
  it('is how many items are not ticked, and is part of the link’s name', async () => {
    const app = await open('/plan')

    await expectCount(app, '2')
    expect(findShopping(app).getAttribute('aria-label')).toBe('Shopping, 2 to buy')
  })

  it('follows a tick here and a notice of a change on another device', async () => {
    const app = await open('/shopping', {
      [`PUT ${base}/shopping-list/items/Flour/checked`]: () =>
        Response.json(makeList(2, makeItem('Lemon', true), makeItem('Flour', true), makeItem('Eggs'))),
    })
    useLiveStore().connect(() => Promise.resolve(householdId))
    await expectCount(app, '2')

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item] [role="checkbox"]')).toHaveLength(2))
    app.root.querySelectorAll<HTMLElement>('[data-shopping-item] [role="checkbox"]')[0]!.click()
    await expectCount(app, '1')

    list = makeList(3, makeItem('Eggs'), makeItem('Milk'), makeItem('Rice'), makeItem('Salt'))
    hubs[0]!.emit({ entity: 'shopping-list', version: 3 })
    await expectCount(app, '4')
  })

  it('starts over with the other household’s list when the member switches', async () => {
    const other = { ...household, id: otherId, name: 'Beach house' }
    const app = await open('/plan', {
      'GET /api/households': () => Response.json([household, other]),
      [`GET /api/households/${otherId}/shopping-list`]: () => Response.json(makeList(1, makeItem('Sunscreen'))),
    })
    await expectCount(app, '2')

    await useHouseholdStore().choose(otherId)

    await expectCount(app, '1')
  })

  it('is not there, and the name is plain, with nothing left to buy', async () => {
    list = makeList(1, makeItem('Lemon', true))
    const app = await open('/plan')
    await waitForAnswers(app)

    expect(readCount(app)).toBeUndefined()
    expect(findShopping(app).hasAttribute('aria-label')).toBe(false)
  })

  it('shows no number and no error when the list cannot be read and none is kept', async () => {
    const app = await open('/plan', { [`GET ${base}/shopping-list`]: () => new Response(null, { status: 500 }) })
    await waitForAnswers(app)

    expect(readCount(app)).toBeUndefined()
    expect(readToasts()).toEqual([])
  })

  it('comes from the list kept on the device without a connection, with waiting changes counted', async () => {
    await writeOffline('household', householdId)
    await writeCopy(householdId, { list: threeWithOneTicked, syncedAt: '2026-12-22T10:00:00Z' })
    await writeQueue(householdId, [{ kind: 'add', itemId: 'Milk', text: 'Milk', seq: 1, label: 'Adding "Milk"' }])
    vi.stubGlobal('navigator', { ...navigator, onLine: false })

    const app = await open('/plan')

    await expectCount(app, '3')
    expect(wasListRead(app)).toBe(false)
  })

  it('is neither shown nor read for on a phone', async () => {
    stubViewport(390)
    // The plan reads the list for itself, so this asks on a page that does not.
    const app = await open('/menus')
    await new Promise((done) => setTimeout(done, 40))

    expect(findShopping(app).querySelector('[data-nav-count]')).toBeNull()
    expect(wasListRead(app)).toBe(false)
  })
})
