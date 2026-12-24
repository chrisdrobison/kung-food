import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PantryDetail, ShoppingItemDetail, ShoppingListDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, makeFraction } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const listPath = `${base}/shopping-list`
const pantryPath = `${base}/pantry`
const cupboardId = 'bbbbbbbb-0000-4000-8000-000000000001'
const freezerId = 'bbbbbbbb-0000-4000-8000-000000000002'

const makeItem = (n: number, text: string, foodId: string | null, checked = true): ShoppingItemDetail => ({
  id: `cccccccc-0000-4000-8000-00000000000${n}`,
  text,
  checked,
  ...(foodId ? { foodId } : {}),
  amount: { parts: [{ quantity: makeFraction(1) }], estimate: false },
  contributions: [{ id: `d${n}`, lineText: text, scale: makeFraction(1), quantity: makeFraction(1) }],
})

let list: ShoppingListDetail
let pantry: PantryDetail
let sent: unknown
let cleared: boolean

const seedListItems = (...items: ShoppingItemDetail[]) => {
  list = { aisles: [{ items }], version: 1 }
}

const apps: { unmount: () => void }[] = []

async function open(extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(
    '/shopping',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${listPath}`]: () => Response.json(list),
      [`GET ${pantryPath}`]: () => Response.json(pantry),
      [`POST ${pantryPath}/stock`]: async (request) => {
        sent = await request.json()
        return Response.json({ ...pantry, version: Number(pantry.version) + 1 })
      },
      [`DELETE ${listPath}/checked`]: () => {
        cleared = true
        list = { aisles: [{ items: list.aisles[0]!.items.filter((item) => !item.checked) }], version: Number(list.version) + 1 }
        return Response.json(list)
      },
      ...extra,
    },
    true,
  )
  apps.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-put-away]')).not.toBeNull())
  return app
}

const findRows = () => [...findDialog()!.querySelectorAll<HTMLElement>('[data-pantry-put]')]
const ownRows = () => [...findDialog()!.querySelectorAll<HTMLElement>('[data-pantry-put][data-own-item]')]
const rowOf = (foodId: string) => findDialog()!.querySelector<HTMLElement>(`[data-pantry-put][data-food-id="${foodId}"]`)!
const selectOf = (foodId: string) => rowOf(foodId).querySelector<HTMLSelectElement>('select')!
const ticked = (foodId: string) => rowOf(foodId).querySelector('[role="checkbox"]')!.getAttribute('aria-checked') === 'true'

const putAwayButton = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector<HTMLButtonElement>('[data-shopping-put-away]')!
const confirmButton = () => findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-put-confirm]')!

async function openSheet(app: Awaited<ReturnType<typeof open>>) {
  putAwayButton(app).click()
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

async function choose(foodId: string, location: string) {
  const select = selectOf(foodId)
  select.value = location
  select.dispatchEvent(new Event('change', { bubbles: true }))
  await vi.waitFor(() => expect(selectOf(foodId).value).toBe(location))
}

beforeEach(async () => {
  sent = null
  cleared = false
  pantry = {
    locations: [
      { id: cupboardId, name: 'Cupboard', stock: [] },
      { id: freezerId, name: 'Freezer', stock: [{ id: 'dddddddd-0000-4000-8000-000000000001', foodId: 'green-pea', name: 'Green pea', state: 'Out' }] },
    ],
    version: 3,
  }
  seedListItems(makeItem(1, 'Green pea', 'green-pea'), makeItem(2, 'Rice', 'rice'), makeItem(3, 'unicorn glitter', null), makeItem(4, 'Lemon', 'lemon', false))
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  apps.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('putting the cart away', () => {
  it('lists each checked food once, ticked, in the location it is stocked in else the first, then each other checked text once as an own item', async () => {
    seedListItems(makeItem(3, 'Dog  food', null), makeItem(1, 'Green pea', 'green-pea'), makeItem(5, 'Green pea', 'green-pea'), makeItem(2, 'Rice', 'rice'), makeItem(6, 'dog food', null), makeItem(7, '!!!', null), makeItem(8, 'Foil', null, false))
    const app = await open()

    await openSheet(app)

    await vi.waitFor(() => expect(findRows()).toHaveLength(3))
    expect(findRows().map((row) => row.getAttribute('data-food-id'))).toEqual(['green-pea', 'rice', null])
    expect(ticked('green-pea')).toBe(true)
    expect(selectOf('green-pea').value).toBe(freezerId)
    expect(selectOf('rice').value).toBe(cupboardId)
    expect(readText(ownRows()[0])).toContain('Dog food')
    expect(readText(ownRows()[0]!.querySelector('[data-pantry-food-note]'))).toBe('New item')
    expect(ownRows()[0]!.querySelector('[role="checkbox"]')!.getAttribute('aria-checked')).toBe('true')
    expect(findDialog()!.querySelector('[data-pantry-put-too-long]')).toBeNull()
  })

  it.each([
    [1, '1 checked item has too long a name and is not offered.'],
    [2, '2 checked items have too long a name and are not offered.'],
  ])('says how many checked items over 100 characters are left out: %i', async (count, sentence) => {
    seedListItems(makeItem(2, 'Rice', 'rice'), ...Array.from({ length: count }, (_, n) => makeItem(5 + n, `${'a'.repeat(100)}${n}`, null)))
    const app = await open()

    await openSheet(app)

    await vi.waitFor(() => expect(findRows()).toHaveLength(1))
    expect(readText(findDialog()!.querySelector('[data-pantry-put-too-long]'))).toBe(sentence)
  })

  it('does not call an own item the pantry already holds new', async () => {
    pantry.locations[1]!.stock.push({ id: 'e9', name: 'Dog Food', state: 'Out' })
    seedListItems(makeItem(3, 'Dog food', null))
    const app = await open()

    await openSheet(app)

    await vi.waitFor(() => expect(findRows()).toHaveLength(1))
    expect(ownRows()[0]!.querySelector('[data-pantry-food-note]')).toBeNull()
  })

  it('puts a checked item that is not a food in as an own item under its words', async () => {
    seedListItems(makeItem(3, 'Dog food', null))
    const app = await open()
    await openSheet(app)
    await vi.waitFor(() => expect(findRows()).toHaveLength(1))

    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-put-confirm]')!.click()

    await vi.waitFor(() => expect(sent).toEqual({ entries: [{ name: 'Dog food', locationId: cupboardId }] }))
  })

  it('puts the ticked things in the pantry, empties the whole cart and says so', async () => {
    const app = await open()
    await openSheet(app)
    await vi.waitFor(() => expect(findRows()).toHaveLength(3))
    await choose('rice', freezerId)
    ownRows()[0]!.querySelector<HTMLElement>('[role="checkbox"]')!.click()
    rowOf('rice').querySelector<HTMLElement>('[role="checkbox"]')!.click()
    await vi.waitFor(() => expect(readText(confirmButton())).toBe('Put 1 thing away'))
    confirmButton().click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(sent).toEqual({ entries: [{ foodId: 'green-pea', locationId: freezerId }] })
    await vi.waitFor(() => expect(readToasts()).toEqual(['1 thing is in the pantry.']))
    expect(cleared).toBe(true)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-cart]')).toBeNull())
  })

  it('only empties the cart when every thing is unticked', async () => {
    const app = await open()
    await openSheet(app)
    await vi.waitFor(() => expect(findRows()).toHaveLength(3))

    ownRows()[0]!.querySelector<HTMLElement>('[role="checkbox"]')!.click()
    rowOf('green-pea').querySelector<HTMLElement>('[role="checkbox"]')!.click()
    rowOf('rice').querySelector<HTMLElement>('[role="checkbox"]')!.click()
    await vi.waitFor(() => expect(readText(confirmButton())).toBe('Empty the cart'))
    expect(sent).toBeNull()
    expect(cleared).toBe(false)
    confirmButton().click()

    await vi.waitFor(() => expect(cleared).toBe(true))
    expect(sent).toBeNull()
  })

  it('defaults a food not stocked anywhere to the location last chosen in the sheet', async () => {
    seedListItems(makeItem(2, 'Rice', 'rice'), makeItem(4, 'Lemon', 'lemon'))
    const app = await open()
    await openSheet(app)
    await vi.waitFor(() => expect(findRows()).toHaveLength(2))
    await choose('rice', freezerId)
    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-put-cancel]')!.click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    await openSheet(app)

    await vi.waitFor(() => expect(findRows()).toHaveLength(2))
    expect(selectOf('lemon').value).toBe(freezerId)
    expect(selectOf('rice').value).toBe(freezerId)
  })

  it('sends the member to add a location when the pantry has none', async () => {
    pantry = { locations: [], version: 0 }
    const app = await open()

    await openSheet(app)

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-pantry-put-no-location]')).not.toBeNull())
    expect(findDialog()!.querySelector('[data-pantry-put-no-location] a')!.getAttribute('href')).toBe('/pantry')
    expect(findDialog()!.querySelector('[data-pantry-put-confirm]')).toBeNull()
  })

  it('keeps the cart when the pantry refuses', async () => {
    const app = await open({
      [`POST ${pantryPath}/stock`]: () => makeProblemResponse(404, 'no-such-pantry-location', 'There is no such location.'),
    })
    await openSheet(app)
    await vi.waitFor(() => expect(findRows()).toHaveLength(3))

    confirmButton().click()

    await expectToast('no longer there')
    expect(cleared).toBe(false)
    expect(findDialog()).not.toBeNull()
  })
})
