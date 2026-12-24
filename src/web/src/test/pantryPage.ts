import 'fake-indexeddb/auto'
import { expect, vi } from 'vitest'
import type { FoundFoodDetail, PantryDetail, PantryLocationDetail, PantryStockRecipeItem, ShoppingListDetail, StockState } from '@/api'
import { useLiveStore } from '@/features/live/useLiveStore'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { resetHubs } from '@/test/liveHubFake'
import { makeUsage } from '@/test/modelUsageFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { findDialog, readText } from '@/test/queries'
import { stubViewport } from '@/test/viewport'

export const base = `/api/households/${householdId}`
export const pantryPath = `${base}/pantry`
export const listPath = `${base}/shopping-list`
export const lid = (n: number) => `bbbbbbbb-0000-4000-8000-00000000000${n}`
export const sid = (n: number) => `cccccccc-0000-4000-8000-00000000000${n}`

/** What the stand-in server holds, and what was last sent to it. */
export const fake = {
  pantry: null as unknown as PantryDetail,
  list: null as unknown as ShoppingListDetail,
  recipes: [] as PantryStockRecipeItem[],
  nextLocation: 3,
  nextStock: 2,
  sent: {} as Record<string, unknown>,
}

export const bump = () => {
  fake.pantry = { ...fake.pantry, version: Number(fake.pantry.version) + 1 }
  return Response.json(fake.pantry)
}
export const location = (id: string) => fake.pantry.locations.find((l) => l.id === id)!
export const stockOf = (id: string) => fake.pantry.locations.flatMap((l) => l.stock).find((s) => s.id === id)!
export const makePeas = (state: StockState = 'Have') => ({ id: sid(1), foodId: 'peas', name: 'Peas', state })
export const makeFreezer = (stock: PantryLocationDetail['stock'] = []): PantryLocationDetail => ({ id: lid(1), name: 'Freezer', stock })
export const makeCupboard = (): PantryLocationDetail => ({ id: lid(2), name: 'Cupboard', stock: [] })
export const makeFound = (id: string, name: string, extra: Partial<FoundFoodDetail> = {}): FoundFoodDetail => ({ id, name, category: 'Vegetable', aisle: 'Produce', exact: false, ...extra })
export const putOnList = (...names: { text: string; foodId?: string; checked?: boolean }[]) => {
  fake.list = {
    version: 1,
    aisles: [{ items: names.map((item, at) => ({ id: `item-${at}`, checked: false, amount: { parts: [], estimate: false }, contributions: [], ...item })) }],
  }
}

export type Answers = Record<string, (request: Request) => Response | Promise<Response>>

function server(): Answers {
  const routes: Answers = {
    [`GET ${pantryPath}`]: () => Response.json(fake.pantry),
    [`GET ${listPath}`]: () => Response.json(fake.list),
    [`POST ${listPath}/items`]: async (request) => {
      const body = (await request.json()) as { id: string; text: string }
      fake.sent.added = [...((fake.sent.added as string[]) ?? []), body.text]
      // As the server does, a catalogue name becomes that food.
      fake.list.aisles[0]!.items.push({ id: body.id, text: body.text, foodId: body.text.toLowerCase(), checked: false, amount: { parts: [], estimate: false }, contributions: [] })
      fake.list = { ...fake.list, version: Number(fake.list.version) + 1 }
      return Response.json(fake.list)
    },
    [`POST ${pantryPath}/locations`]: async (request) => {
      const body = (await request.json()) as { name: string }
      fake.sent.addLocation = body
      if (fake.pantry.locations.some((l) => l.name.toLowerCase() === body.name.trim().toLowerCase()))
        return makeProblemResponse(409, 'pantry-name-taken', 'A location with that name already exists.')
      fake.pantry.locations.push({ id: lid(fake.nextLocation++), name: body.name.trim(), stock: [] })
      return bump()
    },
    [`PUT ${pantryPath}/locations/order`]: async (request) => {
      const body = (await request.json()) as { locationIds: string[] }
      fake.sent.order = body
      fake.pantry.locations = body.locationIds.map(location)
      return bump()
    },
    [`GET ${base}/foods`]: () => Response.json([makeFound('peas', 'Peas'), makeFound('flour', 'Flour')]),
    [`PUT ${pantryPath}/stock`]: async (request) => {
      const body = (await request.json()) as { entries: (Record<string, unknown> & { stockId: string })[] }
      fake.sent.stocks = body
      for (const { stockId, ...values } of body.entries) Object.assign(stockOf(stockId), values)
      return bump()
    },
  }
  for (let n = 1; n <= 3; n++) {
    routes[`DELETE ${pantryPath}/locations/${lid(n)}`] = () => {
      fake.sent.removedLocation = lid(n)
      fake.pantry.locations = fake.pantry.locations.filter((l) => l.id !== lid(n))
      return bump()
    }
    routes[`POST ${pantryPath}/locations/${lid(n)}/stock`] = async (request) => {
      const body = (await request.json()) as { foodId?: string; name?: string; state: StockState }
      fake.sent.stock = body
      // As the server does, words that are exactly a catalogue name are kept as that food.
      const foodId = body.foodId ?? ['peas', 'flour'].find((id) => id === body.name!.toLowerCase())
      const name = foodId ? (foodId === 'peas' ? 'Peas' : 'Flour') : body.name!
      location(lid(n)).stock.push({ id: sid(fake.nextStock++), ...(foodId ? { foodId } : {}), name, state: body.state })
      return bump()
    }
    routes[`GET ${pantryPath}/stock/${sid(n)}/recipes`] = () => Response.json({ recipes: fake.recipes })
    routes[`PUT ${pantryPath}/stock/${sid(n)}/state`] = async (request) => {
      fake.sent.state = await request.json()
      stockOf(sid(n)).state = (fake.sent.state as { state: StockState }).state
      if (stockOf(sid(n)).state === 'Out') delete stockOf(sid(n)).useBy
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/location`] = async (request) => {
      const body = (await request.json()) as { locationId: string }
      fake.sent.move = body
      const stock = stockOf(sid(n))
      fake.pantry.locations.forEach((l) => (l.stock = l.stock.filter((s) => s.id !== sid(n))))
      location(body.locationId).stock.push(stock)
      return bump()
    }
    routes[`DELETE ${pantryPath}/stock/${sid(n)}`] = () => {
      fake.sent.removedStock = sid(n)
      fake.pantry.locations.forEach((l) => (l.stock = l.stock.filter((s) => s.id !== sid(n))))
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/food`] = async (request) => {
      const body = (await request.json()) as { foodId: string }
      fake.sent.link = body
      Object.assign(stockOf(sid(n)), { foodId: body.foodId, name: 'Flour' })
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/use-by`] = async (request) => {
      fake.sent.useBy = await request.json()
      stockOf(sid(n)).useBy = (fake.sent.useBy as { useBy: string | null }).useBy ?? undefined
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/amount`] = async (request) => {
      fake.sent.amount = await request.json()
      stockOf(sid(n)).amount = (fake.sent.amount as { amount: null }).amount
      return bump()
    }
  }
  return routes
}

let mounted: { unmount: () => void } | null = null

export async function open(extra: Answers = {}, width = 1360) {
  stubViewport(width)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(
    '/pantry',
    { 'GET /api/auth/me': () => Response.json(cook), 'GET /api/households': () => Response.json([household]), ...server(), ...extra },
    true,
  )
  mounted = app
  return app
}

export const withModel: Answers = { [`GET ${base}/model-usage`]: () => Response.json(makeUsage()) }

export type App = Awaited<ReturnType<typeof open>>

export async function openReady(extra: Answers = {}, width?: number) {
  const app = await open(extra, width)
  await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-add-box]')).not.toBeNull())
  return app
}

export async function resetPantry() {
  fake.pantry = { locations: [makeFreezer([makePeas()]), makeCupboard()], version: 3 }
  putOnList()
  fake.recipes = []
  fake.nextLocation = 3
  fake.nextStock = 2
  fake.sent = {}
  localStorage.clear()
  await clearOffline()
  resetHubs()
}

export function leavePantry() {
  mounted?.unmount()
  mounted = null
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  useLiveStore().disconnect()
}

export const reads = (app: App) => app.requests.filter((r) => r.method === 'GET' && r.url.endsWith('/pantry')).length
export const countSent = (app: App, method: string, part: string) => app.requests.filter((r) => r.method === method && r.url.includes(part)).length
export const row = (app: App, food: string) => app.root.querySelector<HTMLElement>(`[data-pantry-stock][data-food-id="${food}"]`)
export const rowOfStock = (app: App, stockId: string) => app.root.querySelector<HTMLElement>(`[data-pantry-stock][data-stock-id="${stockId}"]`)!
export const nameButton = (app: App, food: string) => row(app, food)!.querySelector<HTMLButtonElement>('[data-pantry-open]')!
export const stateButton = (app: App, food: string) => row(app, food)!.querySelector<HTMLButtonElement>('[data-pantry-state]')!
export const foodField = (app: App) => app.input('Add an item')
export const panel = () => document.body.querySelector<HTMLElement>('[data-pantry-item-panel]')
export const inPanel = <T extends Element = HTMLElement>(selector: string) => findDialog()?.querySelector<T>(selector) ?? null

export async function openItem(app: App, food: string) {
  await vi.waitFor(() => expect(row(app, food)).not.toBeNull())
  nameButton(app, food).focus()
  nameButton(app, food).click()
  await vi.waitFor(() => expect(panel()).not.toBeNull())
}

/** The choice of this name in one of the panel's two groups of buttons. */
export const choice = (group: 'state' | 'places', label: string) =>
  [...findDialog()!.querySelectorAll<HTMLButtonElement>(`[data-pantry-panel-${group}] [role="radio"]`)].find((button) => readText(button) === label)!

export function type(input: HTMLInputElement, value: string) {
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
}

export function clickInToast(label: string) {
  ;[...document.querySelectorAll<HTMLButtonElement>('[role="region"] li button')].find((button) => readText(button) === label)!.click()
}
