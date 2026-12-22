import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PantryDetail, ShoppingItemDetail, ShoppingListDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findMenuButton, findMenuEntries, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, makeFraction } from '@/test/queries'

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
        return Response.json(list)
      },
      ...extra,
    },
    true,
  )
  apps.push(app)
  await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]').length).toBeGreaterThan(0))
  return app
}

const findRows = () => [...findDialog()!.querySelectorAll<HTMLElement>('[data-pantry-put]')]
const rowOf = (foodId: string) => findDialog()!.querySelector<HTMLElement>(`[data-pantry-put][data-food-id="${foodId}"]`)!
const selectOf = (foodId: string) => rowOf(foodId).querySelector<HTMLSelectElement>('select')!
const ticked = (foodId: string) => rowOf(foodId).querySelector('[role="checkbox"]')!.getAttribute('aria-checked') === 'true'
const text = (element: Element | null) => element?.textContent?.replace(/\s+/g, ' ').trim()

const listMenu = (app: Awaited<ReturnType<typeof open>>) => findMenuButton(app.root, 'More for the shopping list')!

async function openSheet(app: Awaited<ReturnType<typeof open>>) {
  await chooseFromMenu(listMenu(app), 'Put checked in pantry')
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

describe('putting checked items in the pantry', () => {
  it('is offered only when a checked item is a catalogue food', async () => {
    seedListItems(makeItem(3, 'unicorn glitter', null), makeItem(4, 'Lemon', 'lemon', false))
    const app = await open()

    await openMenu(listMenu(app))
    expect(findMenuEntries().map((entry) => entry.textContent?.trim())).toEqual(['Show metric units', 'Clear checked'])
  })

  it('lists each checked food once, ticked, in the location it is stocked in else the first, and says how many are not foods', async () => {
    seedListItems(makeItem(1, 'Green pea', 'green-pea'), makeItem(5, 'Green pea', 'green-pea'), makeItem(2, 'Rice', 'rice'), makeItem(3, 'glitter', null), makeItem(6, 'tape', null))
    const app = await open()

    await openSheet(app)

    await vi.waitFor(() => expect(findRows()).toHaveLength(2))
    expect(findRows().map((row) => row.getAttribute('data-food-id'))).toEqual(['green-pea', 'rice'])
    expect(ticked('green-pea')).toBe(true)
    expect(ticked('rice')).toBe(true)
    expect(selectOf('green-pea').value).toBe(freezerId)
    expect(selectOf('rice').value).toBe(cupboardId)
    expect(text(findDialog()!.querySelector('[data-pantry-put-not-foods]'))).toContain('2 checked items are not foods')
  })

  it('names no count when every checked item is a food', async () => {
    seedListItems(makeItem(2, 'Rice', 'rice'))
    const app = await open()

    await openSheet(app)

    await vi.waitFor(() => expect(findRows()).toHaveLength(1))
    expect(findDialog()!.querySelector('[data-pantry-put-not-foods]')).toBeNull()
  })

  it('sends the ticked foods with their locations, closes with a notice and leaves the list as it is', async () => {
    const app = await open()
    await openSheet(app)
    await vi.waitFor(() => expect(findRows()).toHaveLength(2))
    await choose('rice', freezerId)
    rowOf('rice').querySelector<HTMLElement>('[role="checkbox"]')!.click()
    await vi.waitFor(() => expect(ticked('rice')).toBe(false))
    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-put-confirm]')!.click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(sent).toEqual({ entries: [{ foodId: 'green-pea', locationId: freezerId }] })
    await vi.waitFor(() => expect(readToasts()).toEqual(['Put 1 food in the pantry.']))
    expect(cleared).toBe(false)
    expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(4)
  })

  it('sends nothing until confirmed and has nothing to confirm when all are unticked', async () => {
    const app = await open()
    await openSheet(app)
    await vi.waitFor(() => expect(findRows()).toHaveLength(2))

    rowOf('green-pea').querySelector<HTMLElement>('[role="checkbox"]')!.click()
    rowOf('rice').querySelector<HTMLElement>('[role="checkbox"]')!.click()

    await vi.waitFor(() => expect(findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-put-confirm]')!.disabled).toBe(true))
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

  it('shows the refusal in the sheet and keeps it open', async () => {
    const app = await open({
      [`POST ${pantryPath}/stock`]: () => makeProblemResponse(404, 'no-such-pantry-location', 'There is no such location.'),
    })
    await openSheet(app)
    await vi.waitFor(() => expect(findRows()).toHaveLength(2))

    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-put-confirm]')!.click()

    await expectToast('no longer there')
    expect(findDialog()).not.toBeNull()
  })

  it('is not offered while the list is offline', async () => {
    const app = await open()

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await openMenu(listMenu(app))
    await vi.waitFor(() => expect(findMenuEntries().find((entry) => entry.textContent?.trim() === 'Put checked in pantry')!.hasAttribute('data-disabled')).toBe(true))
  })
})
