import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FoundFoodDetail, PantryDetail, PantryLocationDetail } from '@/api'
import { announceHouseholdChanged } from '@/features/household/householdChange'
import { useLiveStore } from '@/features/live/useLiveStore'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { hubs, resetHubs } from '@/test/liveHubFake'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFromMenu, findMenuButton, findMenuEntries, openMenu } from '@/test/menus'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))

const base = `/api/households/${householdId}`
const pantryPath = `${base}/pantry`
const lid = (n: number) => `bbbbbbbb-0000-4000-8000-00000000000${n}`
const sid = (n: number) => `cccccccc-0000-4000-8000-00000000000${n}`

let pantry: PantryDetail
let nextLocation: number
let nextStock: number
let sent: Record<string, unknown>

const bump = () => {
  pantry = { ...pantry, version: Number(pantry.version) + 1 }
  return Response.json(pantry)
}
const location = (id: string) => pantry.locations.find((l) => l.id === id)!
const stockOf = (id: string) => pantry.locations.flatMap((l) => l.stock).find((s) => s.id === id)!
const makePeas = (state: 'Have' | 'Low' | 'Out' = 'Have') => ({ id: sid(1), foodId: 'peas', name: 'Peas', state })
const makeFreezer = (stock: PantryLocationDetail['stock'] = []): PantryLocationDetail => ({ id: lid(1), name: 'Freezer', stock })
const makeCupboard = (): PantryLocationDetail => ({ id: lid(2), name: 'Cupboard', stock: [] })

const makeFound = (id: string, name: string, extra: Partial<FoundFoodDetail> = {}): FoundFoodDetail => ({ id, name, category: 'Vegetable', aisle: 'Produce', exact: false, ...extra })

type Answers = Record<string, (request: Request) => Response | Promise<Response>>

function server(): Answers {
  const routes: Answers = {
    [`GET ${pantryPath}`]: () => Response.json(pantry),
    [`POST ${pantryPath}/locations`]: async (request) => {
      const body = (await request.json()) as { name: string }
      sent.addLocation = body
      if (pantry.locations.some((l) => l.name.toLowerCase() === body.name.trim().toLowerCase()))
        return makeProblemResponse(409, 'pantry-name-taken', 'A location with that name already exists.')
      pantry.locations.push({ id: lid(nextLocation++), name: body.name.trim(), stock: [] })
      return bump()
    },
    [`PUT ${pantryPath}/locations/order`]: async (request) => {
      const body = (await request.json()) as { locationIds: string[] }
      sent.order = body
      pantry.locations = body.locationIds.map(location)
      return bump()
    },
    [`GET ${base}/foods`]: () =>
      Response.json([
        makeFound('peas', 'Peas'),
        makeFound('flour', 'Flour'),
      ]),
  }
  for (let n = 1; n <= 3; n++) {
    routes[`DELETE ${pantryPath}/locations/${lid(n)}`] = () => {
      sent.removedLocation = lid(n)
      pantry.locations = pantry.locations.filter((l) => l.id !== lid(n))
      return bump()
    }
    routes[`POST ${pantryPath}/locations/${lid(n)}/stock`] = async (request) => {
      const body = (await request.json()) as { foodId?: string; name?: string; state: 'Have' | 'Low' | 'Out' }
      sent.stock = body
      // As the server does, words that are exactly a catalogue name are kept as that food.
      const foodId = body.foodId ?? ['peas', 'flour'].find((id) => id === body.name!.toLowerCase())
      const name = foodId ? (foodId === 'peas' ? 'Peas' : 'Flour') : body.name!
      location(lid(n)).stock.push({ id: sid(nextStock++), ...(foodId ? { foodId } : {}), name, state: body.state })
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/state`] = async (request) => {
      sent.state = await request.json()
      stockOf(sid(n)).state = (sent.state as { state: 'Have' | 'Low' | 'Out' }).state
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/location`] = async (request) => {
      const body = (await request.json()) as { locationId: string }
      sent.move = body
      const stock = stockOf(sid(n))
      pantry.locations.forEach((l) => (l.stock = l.stock.filter((s) => s.id !== sid(n))))
      location(body.locationId).stock.push(stock)
      return bump()
    }
    routes[`DELETE ${pantryPath}/stock/${sid(n)}`] = () => {
      sent.removedStock = sid(n)
      pantry.locations.forEach((l) => (l.stock = l.stock.filter((s) => s.id !== sid(n))))
      return bump()
    }
    routes[`PUT ${pantryPath}/stock`] = async (request) => {
      const body = (await request.json()) as { entries: (Record<string, unknown> & { stockId: string })[] }
      sent.stocks = body
      for (const { stockId, ...values } of body.entries) Object.assign(stockOf(stockId), values)
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/food`] = async (request) => {
      const body = (await request.json()) as { foodId: string }
      sent.link = body
      Object.assign(stockOf(sid(n)), { foodId: body.foodId, name: 'Flour' })
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/use-by`] = async (request) => {
      sent.useBy = await request.json()
      stockOf(sid(n)).useBy = (sent.useBy as { useBy: string | null }).useBy ?? undefined
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/amount`] = async (request) => {
      sent.amount = await request.json()
      stockOf(sid(n)).amount = (sent.amount as { amount: null }).amount
      return bump()
    }
  }
  return routes
}

let mounted: { unmount: () => void } | null = null

async function open(extra: Answers = {}, width = 1360) {
  stubViewport(width)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(
    '/pantry',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      ...server(),
      ...extra,
    },
    true,
  )
  mounted = app
  return app
}

type App = Awaited<ReturnType<typeof open>>
const reads = (app: App) => app.requests.filter((r) => r.method === 'GET' && r.url.endsWith('/pantry')).length
const row = (app: App, food: string) => app.root.querySelector<HTMLElement>(`[data-pantry-stock][data-food-id="${food}"]`)

function type(input: HTMLInputElement, value: string) {
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
}

const makeStateButton = (app: App, food: string, name: string, state: string) =>
  findMenuButton(row(app, food)!, `${name}: ${state}`)!

async function choose(app: App, food: string, state: string) {
  const current = row(app, food)!.getAttribute('data-state')!
  const name = readText(row(app, food)!.querySelector('[data-pantry-stock-name]'))!
  await chooseFromMenu(makeStateButton(app, food, name, current), state)
}

const rowMenu = (app: App, name: string) => findMenuButton(app.root, `More for ${name}`)!
const announced = (app: App) => readText(app.root.querySelector('[data-pantry-announce]'))
const foodField = (app: App) => app.input('Add an item')

async function choosePantryMenuItem(app: App, item: string) {
  await chooseFromMenu(findMenuButton(app.root, 'More for the pantry')!, item)
}

async function openManageLocations(app: App) {
  await choosePantryMenuItem(app, 'Manage locations')
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

const addBox = (app: App) => app.root.querySelector<HTMLElement>('[data-pantry-add-box]')!
const findResult = (app: App, food: string) => app.root.querySelector<HTMLElement>(`[data-pantry-food-result][data-food-id="${food}"]`)
const readResult = (app: App, food: string) =>
  [...findResult(app, food)!.querySelectorAll('[data-pantry-result-part]')].map((part) => readText(part))
const findPlace = (app: App, id: string) => app.root.querySelector<HTMLButtonElement>(`[data-pantry-add-place="${id}"]`)!

/** Focuses the add field and types, as a member does. */
function typeInAddBox(app: App, typed: string) {
  foodField(app).focus()
  type(foodField(app), typed)
}

async function findFood(app: App, typed: string) {
  typeInAddBox(app, typed)
  await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-food-result],[data-pantry-food-nothing]')).not.toBeNull(), { timeout: 2000 })
}

const findTypedRow = (app: App) => app.root.querySelector<HTMLElement>('[data-pantry-food-result][data-pantry-typed]')
const listRows = (app: App) =>
  [...app.root.querySelectorAll('[data-pantry-add-box] [data-pantry-food-result]')].map((result) =>
    [...result.querySelectorAll('[data-pantry-result-part]')].map((part) => readText(part)),
  )

const press = (app: App, key: string) => foodField(app).dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))
const pause = (ms: number) => new Promise((done) => setTimeout(done, ms))
const countSent = (app: App, method: string, part: string) => app.requests.filter((r) => r.method === method && r.url.includes(part)).length

async function openReady(extra: Answers = {}, width?: number) {
  const app = await open(extra, width)
  await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-add-box]')).not.toBeNull())
  return app
}

const answerFoods = (...foods: FoundFoodDetail[]): Answers => ({ [`GET ${base}/foods`]: () => Response.json(foods) })

function clickInToast(label: string) {
  ;[...document.querySelectorAll<HTMLButtonElement>('[role="region"] li button')].find((button) => readText(button) === label)!.click()
}

async function chooseLocationRow(location: string, item: string) {
  const line = findDialog()!.querySelector<HTMLElement>(`[data-pantry-location-row][data-location-id="${location}"]`)!
  await chooseFromMenu(line.querySelector<HTMLButtonElement>('button[aria-haspopup="menu"]')!, item)
  return line
}

beforeEach(async () => {
  pantry = { locations: [makeFreezer([makePeas()]), makeCupboard()], version: 3 }
  nextLocation = 3
  nextStock = 2
  sent = {}
  localStorage.clear()
  await clearOffline()
  resetHubs()
})

afterEach(() => {
  mounted?.unmount()
  mounted = null
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  useLiveStore().disconnect()
})

describe('the pantry page', () => {
  it('is just the form for a first location when the household has none', async () => {
    pantry = { locations: [], version: 0 }
    const app = await open()

    await vi.waitFor(() => expect(app.root.querySelector('input[name="pantry-location"]')).not.toBeNull())
    expect(readText(app.root.querySelector('h1'))).toBe('Pantry')
    expect(readText(app.root.querySelector('[data-pantry-add-location]'))).toBe('Add a location')
    expect(app.root.querySelector('[data-pantry-location]')).toBeNull()
    expect(findMenuButton(app.root, 'More for the pantry')).toBeNull()
    expect(readText(app.root.querySelector('[data-pantry-page]'))).not.toContain('such as')
  })

  it('adds a first location, which then offers a field to add foods, with focus in it', async () => {
    pantry = { locations: [], version: 0 }
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('input[name="pantry-location"]')).not.toBeNull())

    type(app.root.querySelector<HTMLInputElement>('input[name="pantry-location"]')!, ' Freezer ')
    app.root.querySelector<HTMLButtonElement>('[data-pantry-add-location]')!.click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-location]')).not.toBeNull())
    expect(sent.addLocation).toEqual({ name: ' Freezer ' })
    expect(readText(app.root.querySelector('[data-pantry-location] h2'))).toBe('Freezer')
    await vi.waitFor(() => expect(document.activeElement).toBe(foodField(app)))
    expect(app.root.querySelector('input[name="pantry-location"]')).toBeNull()
  })

  it('shows each location with its foods in the household order, and how many foods there are', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

    const sections = [...app.root.querySelectorAll('[data-pantry-location]')]
    expect(sections.map((s) => readText(s.querySelector('h2')))).toEqual(['Freezer', 'Cupboard'])
    expect(sections.map((s) => s.getAttribute('data-location-id'))).toEqual([lid(1), lid(2)])
    expect(readText(row(app, 'peas')!.querySelector('[data-pantry-stock-name]'))).toBe('Peas')
    expect(readText(app.root.querySelector('[data-pantry-count]'))).toBe('1 item')
    expect(app.root.querySelector('[data-pantry-empty]')).toBeNull()
  })

  describe('adding a food', () => {
    it('puts it in the only location as Have, empties the field and keeps focus there, and says what was added', async () => {
      pantry = { locations: [makeFreezer()], version: 3 }
      const app = await openReady()
      expect(app.root.querySelector('[data-pantry-add-place]')).toBeNull()

      await findFood(app, 'pea')
      expect(readResult(app, 'peas')).toEqual(['Peas', 'Add'])
      findResult(app, 'peas')!.click()

      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
      expect(sent.stock).toEqual({ foodId: 'peas', state: 'Have' })
      await vi.waitFor(() => expect(foodField(app).value).toBe(''))
      expect(document.activeElement).toBe(foodField(app))
      await vi.waitFor(() => expect(readToasts()).toEqual(['Added Peas to Freezer.']))
    })

    it('shows the locations to add to when there are two or more, with one chosen, the one used last', async () => {
      const app = await openReady()
      const group = addBox(app).querySelector('[role="group"]')!
      expect(readText(app.root.querySelector(`[id="${group.getAttribute('aria-labelledby')}"]`))).toBe('Add to')
      const readPressed = (on: App) => [lid(1), lid(2)].map((id) => findPlace(on, id).getAttribute('aria-pressed'))
      expect(readPressed(app)).toEqual(['true', 'false'])

      findPlace(app, lid(2)).click()
      await findFood(app, 'flo')
      findResult(app, 'flour')!.click()

      await vi.waitFor(() => expect(readToasts()).toEqual(['Added Flour to Cupboard.']))
      expect(location(lid(2)).stock.map((s) => s.foodId)).toEqual(['flour'])
      mounted?.unmount()
      const again = await openReady()
      expect(readPressed(again)).toEqual(['false', 'true'])
    })

    it('restocks a food the chosen location is out of, and adds no second one', async () => {
      pantry = { locations: [makeFreezer([makePeas('Out')]), makeCupboard()], version: 3 }
      const app = await openReady()

      await findFood(app, 'pea')
      expect(readResult(app, 'peas')).toEqual(['Peas', 'Out', 'Restock'])
      findResult(app, 'peas')!.click()

      await vi.waitFor(() => expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Have'))
      expect(sent.state).toEqual({ state: 'Have' })
      expect(countSent(app, 'POST', '/stock')).toBe(0)
      await vi.waitFor(() => expect(readToasts()).toEqual(['Restocked Peas in Freezer.']))
    })

    it('says a food the chosen location has, and picking it changes nothing', async () => {
      const app = await openReady()

      await findFood(app, 'pea')
      expect(readResult(app, 'peas')).toEqual(['Peas', 'Have', 'Already here'])
      findResult(app, 'peas')!.click()

      await vi.waitFor(() => expect(readToasts()).toEqual(['Peas is already in Freezer.']))
      expect(app.requests.filter((r) => r.method !== 'GET')).toHaveLength(0)
      expect(foodField(app).value).toBe('pea')
    })

    it('says where else a food is held, else which other name matched', async () => {
      const app = await openReady(answerFoods(makeFound('peas', 'Peas', { matchedName: 'garden peas' }), makeFound('green-onion', 'Green onion', { matchedName: 'scallion' })))
      findPlace(app, lid(2)).click()

      await findFood(app, 'a')

      expect(readResult(app, 'peas')).toEqual(['Peas', 'In Freezer', 'Add'])
      expect(readResult(app, 'green-onion')).toEqual(['Green onion', 'scallion', 'Add'])
    })

    it('adds the exact match on Enter pressed before the results arrive, and only once', async () => {
      const app = await openReady(answerFoods(makeFound('flour', 'Flour'), makeFound('peas', 'Peas', { exact: true })))

      typeInAddBox(app, 'peas')
      press(app, 'Enter')
      press(app, 'Enter')
      findPlace(app, lid(2)).click()

      await vi.waitFor(() => expect(location(lid(2)).stock.map((s) => s.foodId)).toEqual(['peas']), { timeout: 2000 })
      await pause(400)
      expect(countSent(app, 'POST', '/stock')).toBe(1)
      expect(foodField(app).value).toBe('')
      expect(document.activeElement).toBe(foodField(app))
    })

    it('adds exactly what was typed on Enter when no food has that name, waiting for the results first', async () => {
      const app = await openReady()
      findPlace(app, lid(2)).click()

      typeInAddBox(app, 'chili crisp')
      press(app, 'Enter')
      expect(countSent(app, 'POST', '/stock')).toBe(0)

      await vi.waitFor(() => expect(location(lid(2)).stock.map((s) => s.name)).toEqual(['chili crisp']), { timeout: 2000 })
      expect(sent.stock).toEqual({ name: 'chili crisp', state: 'Have' })
      await expectToast('Added chili crisp to Cupboard.')
      expect(foodField(app).value).toBe('')
    })

    it('ends the list with the typed text, after the foods and the own items that hold it', async () => {
      pantry = {
        locations: [
          makeFreezer([{ id: sid(1), name: 'Peas and carrots mix', state: 'Low' }]),
          { ...makeCupboard(), stock: [{ id: sid(2), name: 'Split PEA soup', state: 'Have' }, { id: sid(3), name: 'Dog food', state: 'Have' }] },
        ],
        version: 3,
      }
      const app = await openReady(answerFoods(makeFound('peas', 'Peas')))
      findPlace(app, lid(2)).click()

      await findFood(app, 'pea')

      expect(listRows(app)).toEqual([
        ['Peas', 'Add'],
        ['Peas and carrots mix', 'In Freezer', 'Add'],
        ['Split PEA soup', 'Have', 'Already here'],
        ['“pea”', 'New item', 'Add'],
      ])
    })

    it('restocks an own item of the chosen location, and takes it on Enter instead of adding the words again', async () => {
      pantry = { locations: [makeFreezer([{ id: sid(1), name: 'Chili Crisp', state: 'Out' }])], version: 3 }
      const app = await openReady(answerFoods())

      await findFood(app, 'chili crisp')
      expect(listRows(app)).toEqual([['Chili Crisp', 'Out', 'Restock']])
      press(app, 'Enter')

      await vi.waitFor(() => expect(stockOf(sid(1)).state).toBe('Have'))
      expect(countSent(app, 'POST', '/stock')).toBe(0)
      await expectToast('Restocked Chili Crisp in Freezer.')
    })

    it('adds an own item held elsewhere under its own words on Enter, with no row that calls it new', async () => {
      pantry = { locations: [makeFreezer([{ id: sid(1), name: 'Chili Crisp', state: 'Have' }]), makeCupboard()], version: 3 }
      const app = await openReady(answerFoods())
      findPlace(app, lid(2)).click()

      await findFood(app, 'chili crisp')
      expect(listRows(app)).toEqual([['Chili Crisp', 'In Freezer', 'Add']])
      press(app, 'Enter')

      await vi.waitFor(() => expect(sent.stock).toEqual({ name: 'Chili Crisp', state: 'Have' }))
    })

    it.each([
      ['a food has exactly that name', () => answerFoods(makeFound('peas', 'Peas', { exact: true })), 'peas'],
      ['the text has no letter or digit', () => answerFoods(), '!!'],
    ])('has no row for the typed text when %s', async (_, answers, typed) => {
      const app = await openReady(answers())

      await findFood(app, typed)

      expect(findTypedRow(app)).toBeNull()
    })

    it('takes the row for the typed text away while the results are for an earlier text', async () => {
      let hold = false
      const app = await openReady({ [`GET ${base}/foods`]: () => (hold ? new Promise<Response>(() => {}) : Response.json([makeFound('peas', 'Peas')])) })
      await findFood(app, 'p')
      expect(findTypedRow(app)).not.toBeNull()

      hold = true
      typeInAddBox(app, 'pe')

      await vi.waitFor(() => expect(findTypedRow(app)).toBeNull())
      expect(findResult(app, 'peas')).not.toBeNull()
    })

    it('still offers the typed text when the search failed, and undoes by what the server added under its own name', async () => {
      const app = await openReady({ [`GET ${base}/foods`]: () => makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') })
      findPlace(app, lid(2)).click()
      typeInAddBox(app, 'flour')
      await vi.waitFor(() => expect(findTypedRow(app)).not.toBeNull(), { timeout: 2000 })
      expect(app.root.querySelector('[data-pantry-search-failed]')).not.toBeNull()

      findTypedRow(app)!.click()

      await expectToast('Added Flour to Cupboard.')
      clickInToast('Undo')
      await vi.waitFor(() => expect(location(lid(2)).stock).toEqual([]))
    })

    it('forgets an Enter when the text changes before its results arrive', async () => {
      const app = await openReady(answerFoods(makeFound('flour', 'Flour', { exact: true })))

      typeInAddBox(app, 'flour')
      press(app, 'Enter')
      typeInAddBox(app, 'flours')
      await vi.waitFor(() => expect(findResult(app, 'flour')).not.toBeNull(), { timeout: 2000 })
      await pause(50)

      expect(countSent(app, 'POST', '/stock')).toBe(0)
    })

    it('tells a screen reader how many foods there are, and says when there is none', async () => {
      let foods = [makeFound('peas', 'Peas'), makeFound('flour', 'Flour')]
      const app = await openReady({ [`GET ${base}/foods`]: () => Response.json(foods) })
      const told = () => readText(addBox(app).querySelector('[data-pantry-add-status]'))

      await findFood(app, 'p')
      await vi.waitFor(() => expect(told()).toBe('3 to pick. Use the up and down arrows and Enter.'))

      foods = []
      typeInAddBox(app, '!!')
      await vi.waitFor(() => expect(readText(app.root.querySelector('[data-pantry-food-nothing]'))).toBe('No food by that name.'), { timeout: 2000 })
      expect(told()).toBe('No food by that name.')
    })

    it('keeps the old rows while newer ones load', async () => {
      let hold = false
      const app = await openReady({ [`GET ${base}/foods`]: () => (hold ? new Promise<Response>(() => {}) : Response.json([makeFound('peas', 'Peas')])) })
      await findFood(app, 'p')

      hold = true
      typeInAddBox(app, 'pe')
      await pause(400)

      expect(findResult(app, 'peas')).not.toBeNull()
    })

    it('says a failed search among the results, and tries again', async () => {
      let failing = true
      const app = await openReady({
        [`GET ${base}/foods`]: () => (failing ? makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') : Response.json([makeFound('peas', 'Peas')])),
      })

      typeInAddBox(app, 'pea')
      await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-search-failed]')).not.toBeNull(), { timeout: 2000 })
      expect(readText(app.root.querySelector('[data-pantry-search-failed]'))).toContain('Something went wrong.')
      failing = false
      app.button('Try again').click()

      await vi.waitFor(() => expect(findResult(app, 'peas')).not.toBeNull(), { timeout: 2000 })
      expect(app.root.querySelector('[data-pantry-search-failed]')).toBeNull()
    })

    it('keeps the text and the results when the save is refused', async () => {
      const app = await openReady({ [`POST ${pantryPath}/locations/${lid(2)}/stock`]: () => makeProblemResponse(400, 'pantry-food-unknown', 'Unknown.') })
      findPlace(app, lid(2)).click()
      await findFood(app, 'flo')

      findResult(app, 'flour')!.click()

      await expectToast('Kung Food does not know that food.')
      expect(foodField(app).value).toBe('flo')
      expect(findResult(app, 'flour')).not.toBeNull()
      expect(document.activeElement).toBe(foodField(app))
    })

    it('closes the results on Escape, on focus leaving the box and on a press outside it', async () => {
      const app = await openReady()
      const isOpen = () => findResult(app, 'flour') !== null

      await findFood(app, 'flo')
      press(app, 'Escape')
      await vi.waitFor(() => expect(isOpen()).toBe(false))

      await findFood(app, 'flou')
      findMenuButton(app.root, 'More for the pantry')!.focus()
      await vi.waitFor(() => expect(isOpen()).toBe(false))

      foodField(app).focus()
      await vi.waitFor(() => expect(isOpen()).toBe(true))
      app.root.querySelector('h1')!.dispatchEvent(new Event('pointerdown', { bubbles: true }))
      await vi.waitFor(() => expect(isOpen()).toBe(false))
    })

    describe('undo', () => {
      it('takes away what was added, and keeps one toast for the last change', async () => {
        const app = await openReady()
        findPlace(app, lid(2)).click()
        await findFood(app, 'pea')
        findResult(app, 'peas')!.click()
        await vi.waitFor(() => expect(readToasts()).toEqual(['Added Peas to Cupboard.']))
        await findFood(app, 'flo')
        findResult(app, 'flour')!.click()
        await vi.waitFor(() => expect(readToasts()).toEqual(['Added Flour to Cupboard.']))

        clickInToast('Undo')

        await vi.waitFor(() => expect(location(lid(2)).stock.map((s) => s.foodId)).toEqual(['peas']))
        await vi.waitFor(() => expect(readToasts()).toEqual(['Undone.']))
      })

      it('puts a restocked food back as it was', async () => {
        pantry = { locations: [makeFreezer([makePeas('Low')]), makeCupboard()], version: 3 }
        const app = await openReady()
        await findFood(app, 'pea')
        findResult(app, 'peas')!.click()
        await vi.waitFor(() => expect(readToasts()).toEqual(['Restocked Peas in Freezer.']))

        clickInToast('Undo')

        await vi.waitFor(() => expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Low'))
        expect(countSent(app, 'DELETE', '/stock')).toBe(0)
      })
    })

    describe('on a phone', () => {
      const isFull = (app: App) => addBox(app).hasAttribute('data-full')
      const done = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-pantry-add-done]')
      const readLine = (app: App) => readText(addBox(app).querySelector('[data-pantry-add-said]'))

      it('fills the screen while the field is in use, with the same field, until Done', async () => {
        const app = await openReady({}, 390)
        const field = foodField(app)
        expect(isFull(app)).toBe(false)

        field.focus()

        await vi.waitFor(() => expect(isFull(app)).toBe(true))
        expect(foodField(app)).toBe(field)
        expect(document.documentElement.style.overflow).toBe('hidden')
        done(app)!.click()
        await vi.waitFor(() => expect(isFull(app)).toBe(false))
        expect(document.activeElement).not.toBe(field)
        expect(document.documentElement.style.overflow).toBe('')
      })

      it('gives the pantry back on a second Escape, or when focus goes elsewhere, but not on a bare blur', async () => {
        const app = await openReady({}, 390)
        await findFood(app, 'flo')
        foodField(app).blur()
        await pause(20)
        expect(isFull(app)).toBe(true)

        foodField(app).focus()
        press(app, 'Escape')
        await vi.waitFor(() => expect(findResult(app, 'flour')).toBeNull())
        expect(isFull(app)).toBe(true)
        press(app, 'Escape')
        await vi.waitFor(() => expect(isFull(app)).toBe(false))

        foodField(app).focus()
        await vi.waitFor(() => expect(isFull(app)).toBe(true))
        findMenuButton(app.root, 'More for the pantry')!.focus()
        await vi.waitFor(() => expect(isFull(app)).toBe(false))
      })

      it('says the change under the field with Undo, and shows no toast', async () => {
        const app = await openReady({}, 390)
        await findFood(app, 'flo')

        findResult(app, 'flour')!.click()

        await vi.waitFor(() => expect(readLine(app)).toBe('Added Flour to Freezer.'))
        expect(readToasts()).toEqual([])
        expect(isFull(app)).toBe(true)
        expect(document.activeElement).toBe(foodField(app))
        app.root.querySelector<HTMLButtonElement>('[data-pantry-add-undo]')!.click()

        await vi.waitFor(() => expect(readLine(app)).toBe('Undone.'))
        expect(row(app, 'flour')).toBeNull()
        expect(app.root.querySelector('[data-pantry-add-undo]')).toBeNull()
      })

      it('says why a save was refused inside the box', async () => {
        const app = await openReady({ [`POST ${pantryPath}/locations/${lid(1)}/stock`]: () => makeProblemResponse(400, 'pantry-food-unknown', 'Unknown.') }, 390)
        await findFood(app, 'flo')

        findResult(app, 'flour')!.click()

        await vi.waitFor(() => expect(readText(addBox(app).querySelector('[data-pantry-add-problem]'))).toBe('Kung Food does not know that food.'))
      })
    })
  })

  describe('the state of a food', () => {
    it('is a button named by the food and the state, and opens the three states with the current one marked', async () => {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
      const button = makeStateButton(app, 'peas', 'Peas', 'Have')
      expect(readText(button)).toBe('Have')

      await openMenu(button)

      expect(findMenuEntries().map((e) => [readText(e), e.getAttribute('aria-checked')])).toEqual([
        ['Have', 'true'],
        ['Low', 'false'],
        ['Out', 'false'],
      ])
    })

    it('changes to Low, and says so to a screen reader only after the server accepted it', async () => {
      let accept!: () => void
      const gate = new Promise<void>((resolve) => (accept = resolve))
      const app = await open({
        [`PUT ${pantryPath}/stock/${sid(1)}/state`]: async (request) => {
          sent.state = await request.json()
          await gate
          stockOf(sid(1)).state = 'Low'
          return bump()
        },
      })
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
      const region = app.root.querySelector('[data-pantry-announce]')!
      expect(region.getAttribute('role')).toBe('status')
      expect(region.className).toContain('sr-only')

      await choose(app, 'peas', 'Low')
      await vi.waitFor(() => expect(sent.state).toEqual({ state: 'Low' }))
      expect(announced(app)).toBe('')
      expect(makeStateButton(app, 'peas', 'Peas', 'Have').disabled).toBe(false)
      accept()

      await vi.waitFor(() => expect(announced(app)).toBe('Peas: Low.'))
      expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Low')
      expect(readText(makeStateButton(app, 'peas', 'Peas', 'Low'))).toBe('Low')
      expect(app.requests.filter((r) => r.method === 'PUT')).toHaveLength(1)
    })

    it('sends nothing when the state already held is chosen', async () => {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

      await choose(app, 'peas', 'Have')

      expect(app.requests.filter((r) => r.method === 'PUT')).toHaveLength(0)
    })

    it('has the words Have, Low and Out on the button, so the state is not told by colour alone', async () => {
      pantry = { locations: [makeFreezer([makePeas('Out')])], version: 3 }
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

      expect(readText(makeStateButton(app, 'peas', 'Peas', 'Out'))).toBe('Out')
    })
  })

  describe('the menu of a food', () => {
    const seedTwoLocationsWithPeas = () => {
      pantry = { locations: [makeFreezer([makePeas()]), makeCupboard()], version: 3 }
    }

    it('offers the amount, a move to each location that does not hold the food, and removing, last', async () => {
      pantry = { locations: [makeFreezer([makePeas()]), makeCupboard(), { id: lid(3), name: 'Fridge', stock: [] }], version: 3 }
      location(lid(3)).stock.push({ id: sid(2), foodId: 'peas', name: 'Peas', state: 'Have' })
      pantry.locations[1]!.stock.push()
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

      await openMenu(findMenuButton(row(app, 'peas')!, 'More for Peas')!)

      expect(findMenuEntries().map((e) => readText(e))).toEqual(['Set amount', 'Set use-by date', 'Move to Cupboard', 'Remove from Freezer'])
    })

    it('moves the food, says so, and puts focus on the menu of the row that took its place', async () => {
      seedTwoLocationsWithPeas()
      location(lid(1)).stock.push({ id: sid(2), foodId: 'flour', name: 'Flour', state: 'Low' })
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

      await chooseFromMenu(findMenuButton(row(app, 'peas')!, 'More for Peas')!, 'Move to Cupboard')

      await vi.waitFor(() => expect(sent.move).toEqual({ locationId: lid(2) }))
      await vi.waitFor(() => expect(location(lid(2)).stock.map((s) => s.foodId)).toEqual(['peas']))
      await vi.waitFor(() => expect(app.root.querySelector(`[data-location-id="${lid(2)}"] [data-food-id="peas"]`)).not.toBeNull())
      expect(app.root.querySelector(`[data-location-id="${lid(1)}"] [data-food-id="peas"]`)).toBeNull()
      expect(announced(app)).toBe('Moved Peas to Cupboard.')
      await vi.waitFor(() => expect(document.activeElement).toBe(findMenuButton(row(app, 'flour')!, 'More for Flour')))
    })

    it('sets an amount, shows it, and clears it', async () => {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

      await chooseFromMenu(rowMenu(app, 'Peas'), 'Set amount')
      await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('input[name="pantry-amount"]')).not.toBeNull())
      type(row(app, 'peas')!.querySelector<HTMLInputElement>('input[name="pantry-amount"]')!, '1.5')
      const unit = row(app, 'peas')!.querySelector<HTMLSelectElement>('select')!
      unit.value = 'kg'
      unit.dispatchEvent(new Event('change', { bubbles: true }))
      row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-amount-save]')!.click()

      await vi.waitFor(() => expect(readText(row(app, 'peas')!.querySelector('[data-pantry-amount]'))).toBe('1.5 kg'))
      expect(sent.amount).toEqual({ amount: { quantity: { numerator: 3, denominator: 2 }, unit: 'kg' } })
      expect(document.activeElement).toBe(rowMenu(app, 'Peas'))

      await chooseFromMenu(rowMenu(app, 'Peas'), 'Change amount')
      await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('[data-pantry-amount-clear]')).not.toBeNull())
      row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-amount-clear]')!.click()

      await vi.waitFor(() => expect(sent.amount).toEqual({ amount: null }))
      await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('[data-pantry-amount]')).toBeNull())
    })

    it('says why an amount that is not a number was not sent', async () => {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

      await chooseFromMenu(rowMenu(app, 'Peas'), 'Set amount')
      await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('input[name="pantry-amount"]')).not.toBeNull())
      type(row(app, 'peas')!.querySelector<HTMLInputElement>('input[name="pantry-amount"]')!, 'lots')
      row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-amount-save]')!.click()

      await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('[data-pantry-amount-problem]')).not.toBeNull())
      expect(sent.amount).toBeUndefined()
    })

    describe('the use-by date', () => {
      const useByInput = (app: App) => row(app, 'peas')!.querySelector<HTMLInputElement>('input[name="pantry-use-by"]')
      const words = (app: App) => readText(row(app, 'peas')!.querySelector('[data-pantry-use-by]'))

      beforeEach(() => {
        vi.useFakeTimers({ toFake: ['Date'] })
        vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
      })
      afterEach(() => vi.useRealTimers())

      it('sets a date, shows it under the name, changes it and clears it', async () => {
        const app = await open()
        await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
        expect(words(app)).toBeUndefined()

        await chooseFromMenu(rowMenu(app, 'Peas'), 'Set use-by date')
        await vi.waitFor(() => expect(useByInput(app)).not.toBeNull())
        expect(document.activeElement).toBe(useByInput(app))
        expect(row(app, 'peas')!.querySelector('[data-pantry-use-by-clear]')).toBeNull()
        type(useByInput(app)!, '2026-12-18')
        row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-use-by-save]')!.click()

        await vi.waitFor(() => expect(words(app)).toBe('Use by Friday'))
        expect(sent.useBy).toEqual({ useBy: '2026-12-18' })
        expect(useByInput(app)).toBeNull()
        expect(document.activeElement).toBe(rowMenu(app, 'Peas'))

        await chooseFromMenu(rowMenu(app, 'Peas'), 'Change use-by date')
        await vi.waitFor(() => expect(useByInput(app)!.value).toBe('2026-12-18'))
        type(useByInput(app)!, '2026-12-16')
        row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-use-by-save]')!.click()
        await vi.waitFor(() => expect(words(app)).toBe('Use by today'))

        await chooseFromMenu(rowMenu(app, 'Peas'), 'Change use-by date')
        await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('[data-pantry-use-by-clear]')).not.toBeNull())
        row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-use-by-clear]')!.click()
        await vi.waitFor(() => expect(sent.useBy).toEqual({ useBy: null }))
        await vi.waitFor(() => expect(words(app)).toBeUndefined())
      })

      it('says a past date in the bad tone and today and tomorrow in the caution tone', async () => {
        pantry = {
          locations: [makeFreezer([{ ...makePeas(), useBy: '2026-12-12' }, { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Low', useBy: '2026-12-17' }]), makeCupboard()],
          version: 3,
        }
        const app = await open()
        await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

        const past = row(app, 'peas')!.querySelector('[data-pantry-use-by]')!
        const soon = row(app, 'flour')!.querySelector('[data-pantry-use-by]')!
        expect(readText(past)).toBe('Use-by date was 12 Dec')
        expect(past.className).toContain('text-tone-bad-ink')
        expect(readText(soon)).toBe('Use by tomorrow')
        expect(soon.className).toContain('text-tone-caution-ink')
      })

      it('is not offered for a food that is out', async () => {
        pantry = { locations: [makeFreezer([makePeas('Out')]), makeCupboard()], version: 3 }
        const app = await open()
        await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

        await openMenu(rowMenu(app, 'Peas'))

        expect(findMenuEntries().map((e) => readText(e))).not.toContain('Set use-by date')
      })

      it('closes the amount form when its own opens, and the other way', async () => {
        const app = await open()
        await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
        const amount = () => row(app, 'peas')!.querySelector('input[name="pantry-amount"]')

        await chooseFromMenu(rowMenu(app, 'Peas'), 'Set amount')
        await vi.waitFor(() => expect(amount()).not.toBeNull())
        await chooseFromMenu(rowMenu(app, 'Peas'), 'Set use-by date')
        await vi.waitFor(() => expect(useByInput(app)).not.toBeNull())
        expect(amount()).toBeNull()

        await chooseFromMenu(rowMenu(app, 'Peas'), 'Set amount')
        await vi.waitFor(() => expect(amount()).not.toBeNull())
        expect(useByInput(app)).toBeNull()
      })
    })

    describe('removing a food', () => {
      const amount = { quantity: { numerator: '1', denominator: '2' }, unit: 'kg' }
      const findHeld = () => location(lid(1)).stock

      async function removeAndUndo(app: App, name: string) {
        await chooseFromMenu(rowMenu(app, name), 'Remove from Freezer')
        await vi.waitFor(() => expect(readToasts()).toEqual([`Removed ${name} from Freezer.`]))
        clickInToast('Undo')
      }

      it('is undone with its state, amount and use-by date', async () => {
        pantry = { locations: [makeFreezer([{ ...makePeas('Low'), amount, useBy: '2026-12-30' }]), makeCupboard()], version: 3 }
        const app = await openReady()

        await removeAndUndo(app, 'Peas')

        await vi.waitFor(() => expect(readToasts()).toEqual(['Undone.']))
        expect(findHeld()).toEqual([{ id: sid(2), foodId: 'peas', name: 'Peas', state: 'Low', amount, useBy: '2026-12-30' }])
        await vi.waitFor(() => expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Low'))
      })

      it('is undone by stocking it again, when it had no amount or date', async () => {
        const app = await openReady()

        await removeAndUndo(app, 'Peas')

        await vi.waitFor(() => expect(readToasts()).toEqual(['Undone.']))
        expect(sent.stock).toEqual({ foodId: 'peas', state: 'Have' })
        expect(countSent(app, 'PUT', '/pantry/stock')).toBe(0)
      })

      it('is undone by its name when it is an own item', async () => {
        pantry = { locations: [makeFreezer([{ id: sid(1), name: 'Grandma’s jam', state: 'Out' }]), makeCupboard()], version: 3 }
        const app = await openReady()

        await removeAndUndo(app, 'Grandma’s jam')

        await vi.waitFor(() => expect(readToasts()).toEqual(['Undone.']))
        expect(sent.stock).toEqual({ name: 'Grandma’s jam', state: 'Out' })
      })

      it.each([
        ['stocking it', 'POST', `${pantryPath}/locations/${lid(1)}/stock`],
        ['setting its date', 'PUT', `${pantryPath}/stock`],
      ])('says why when %s is refused on Undo', async (_, method, path) => {
        pantry = { locations: [makeFreezer([{ ...makePeas(), useBy: '2026-12-30' }]), makeCupboard()], version: 3 }
        const app = await openReady({ [`${method} ${path}`]: () => makeProblemResponse(409, 'pantry-full', 'The pantry is full.') })

        await removeAndUndo(app, 'Peas')

        await vi.waitFor(() => expect(readToasts()).toEqual([expect.stringContaining('The pantry is full.')]))
      })

      it('offers no Undo when it is refused', async () => {
        const app = await openReady({ [`DELETE ${pantryPath}/stock/${sid(1)}`]: () => makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') })

        await chooseFromMenu(rowMenu(app, 'Peas'), 'Remove from Freezer')

        await expectToast('Something went wrong.')
        expect(document.querySelector('[role="region"] li')!.textContent).not.toContain('Undo')
        expect(row(app, 'peas')).not.toBeNull()
      })

      it.each([
        ['the household changes', () => announceHouseholdChanged()],
        ['the device’s data is cleared', () => void clearOffline()],
      ])('takes the Undo away when %s', async (_, leave) => {
        const app = await openReady()
        await chooseFromMenu(rowMenu(app, 'Peas'), 'Remove from Freezer')
        await vi.waitFor(() => expect(readToasts()).toEqual(['Removed Peas from Freezer.']))

        leave()

        await vi.waitFor(() => expect(readToasts()).toEqual([]))
      })

      const makeStocked = () => {
        pantry = {
          locations: [
            makeFreezer([
              { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Have' },
              makePeas(),
              { id: sid(3), foodId: 'rice', name: 'Rice', state: 'Out' },
            ]),
            makeCupboard(),
          ],
          version: 3,
        }
      }

      it('takes it away, says so, and puts focus on the menu of the next row', async () => {
        makeStocked()
        const app = await open()
        await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

        await chooseFromMenu(rowMenu(app, 'Peas'), 'Remove from Freezer')

        await vi.waitFor(() => expect(row(app, 'peas')).toBeNull())
        await vi.waitFor(() => expect(readToasts()).toEqual(['Removed Peas from Freezer.']))
        await vi.waitFor(() => expect(document.activeElement).toBe(rowMenu(app, 'Rice')))
      })

      it('puts focus on the menu of the row before when the last row goes', async () => {
        makeStocked()
        const app = await open()
        await vi.waitFor(() => expect(row(app, 'rice')).not.toBeNull())

        await chooseFromMenu(rowMenu(app, 'Rice'), 'Remove from Freezer')

        await vi.waitFor(() => expect(row(app, 'rice')).toBeNull())
        await vi.waitFor(() => expect(document.activeElement).toBe(rowMenu(app, 'Peas')))
      })

      it('puts focus on the field to add a food when no row is left in the location', async () => {
        const app = await open()
        await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

        await chooseFromMenu(rowMenu(app, 'Peas'), 'Remove from Freezer')

        await vi.waitFor(() => expect(row(app, 'peas')).toBeNull())
        await vi.waitFor(() => expect(document.activeElement).toBe(foodField(app)))
      })
    })

    it('never disables its own button while a change is on its way, only the items', async () => {
      let accept!: () => void
      const gate = new Promise<void>((resolve) => (accept = resolve))
      const app = await open({
        [`PUT ${pantryPath}/stock/${sid(1)}/state`]: async () => {
          await gate
          return bump()
        },
      })
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

      await choose(app, 'peas', 'Out')

      expect(rowMenu(app, 'Peas').disabled).toBe(false)
      await openMenu(rowMenu(app, 'Peas'))
      expect(findMenuEntries().every((entry) => entry.hasAttribute('data-disabled'))).toBe(true)
      accept()
    })
  })

  it('asks before it removes a location that holds foods, and says they go too', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await openManageLocations(app)

    await chooseLocationRow(lid(1), 'Remove')

    await vi.waitFor(() => expect(readText(findDialog())).toContain('Remove Freezer and the 1 item in it?'))
    expect(sent.removedLocation).toBeUndefined()
    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-location-remove-confirm]')!.click()

    await vi.waitFor(() => expect(sent.removedLocation).toBe(lid(1)))
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(1))
    expect(row(app, 'peas')).toBeNull()
  })

  it('removes an empty location at once', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await openManageLocations(app)

    await chooseLocationRow(lid(2), 'Remove')

    await vi.waitFor(() => expect(sent.removedLocation).toBe(lid(2)))
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(1))
    expect(readText(findDialog())).not.toContain('Remove Cupboard and')
  })

  it('keeps the four things to do with a location in a menu, with the ends of the order not offered to move further', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await openManageLocations(app)
    const line = (id: string) => findDialog()!.querySelector<HTMLElement>(`[data-pantry-location-row][data-location-id="${id}"]`)!

    expect(line(lid(1)).querySelectorAll('button')).toHaveLength(1)
    await openMenu(line(lid(1)).querySelector('button')!)
    expect(findMenuEntries().map((e) => [readText(e), e.hasAttribute('data-disabled')])).toEqual([
      ['Rename', false],
      ['Move up', true],
      ['Move down', false],
      ['Remove', false],
    ])
  })

  it('sends the whole order when a location moves down', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await openManageLocations(app)

    await chooseLocationRow(lid(1), 'Move down')

    await vi.waitFor(() => expect(sent.order).toEqual({ locationIds: [lid(2), lid(1)] }))
    await vi.waitFor(() =>
      expect([...app.root.querySelectorAll('[data-pantry-location]')].map((s) => s.getAttribute('data-location-id'))).toEqual([lid(2), lid(1)]),
    )
  })

  it('renames a location, with Save as a second button and Done the one filled button', async () => {
    const app = await open({
      [`PUT ${pantryPath}/locations/${lid(2)}`]: async (request) => {
        sent.rename = await request.json()
        location(lid(2)).name = (sent.rename as { name: string }).name
        return bump()
      },
    })
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await openManageLocations(app)

    const line = await chooseLocationRow(lid(2), 'Rename')
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('name')).toBe('pantry-location-name'))
    type(line.querySelector<HTMLInputElement>('input[name="pantry-location-name"]')!, 'Pantry shelf')
    const save = line.querySelector<HTMLButtonElement>('[data-pantry-location-rename-save]')!
    expect(save.className).toContain('ring-edge')
    expect(findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-locations-done]')!.className).not.toContain('ring-edge')
    save.click()

    await vi.waitFor(() => expect(sent.rename).toEqual({ name: 'Pantry shelf' }))
    expect(document.activeElement).toBe(line.querySelector('button[aria-haspopup="menu"]'))
    await vi.waitFor(() =>
      expect(readText(app.root.querySelector(`[data-pantry-location][data-location-id="${lid(2)}"] h2`))).toBe('Pantry shelf'),
    )
  })

  describe('adding a location from the menu of the pantry', () => {
    it('opens a small dialog that closes when the server accepted the name', async () => {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

      await choosePantryMenuItem(app, 'Add a location')
      await vi.waitFor(() => expect(findDialog()).not.toBeNull())
      expect(findDialog()!.querySelector('label')!.textContent).toContain('New location')
      type(findDialog()!.querySelector<HTMLInputElement>('input[name="pantry-location"]')!, 'Fridge')
      expect(readText(findDialog()!.querySelector('[data-pantry-add-location]'))).toBe('Add a location')
      findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-add-location]')!.click()

      await vi.waitFor(() => expect(findDialog()).toBeNull())
      expect(sent.addLocation).toEqual({ name: 'Fridge' })
      expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(3)
    })

    it('says in a sentence inside the dialog when the name is taken, and stays open', async () => {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
      await choosePantryMenuItem(app, 'Add a location')
      await vi.waitFor(() => expect(findDialog()).not.toBeNull())

      type(findDialog()!.querySelector<HTMLInputElement>('input[name="pantry-location"]')!, 'freezer')
      findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-add-location]')!.click()

      await expectToast('A location with that name already exists.')
      expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(2)

      findDialog()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
      await vi.waitFor(() => expect(findDialog()).toBeNull())
      await vi.waitFor(() => expect(readToasts()).toEqual([]))
    })
  })

  it('says it could not load, and tries again', async () => {
    let failing = true
    const app = await open({
      [`GET ${pantryPath}`]: () => (failing ? makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') : Response.json(pantry)),
    })

    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-failed]')).not.toBeNull())
    failing = false
    app.button('Try again').click()

    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    expect(app.root.querySelector('[data-pantry-failed]')).toBeNull()
  })

  it('says it needs a connection when offline and never asks the server', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open()

    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-offline]')).not.toBeNull())
    expect(readText(app.root.querySelector('[data-pantry-offline]'))).toBe('The pantry needs a connection.')
    expect(readText(app.root.querySelector('h1'))).toBe('Pantry')
    expect(app.requests.some((r) => r.url.endsWith('/pantry'))).toBe(false)
  })

  it('disables the controls of what it holds when the connection goes', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(makeStateButton(app, 'peas', 'Peas', 'Have').disabled).toBe(true))
    expect(rowMenu(app, 'Peas').disabled).toBe(true)
    expect(findMenuButton(app.root, 'More for the pantry')!.disabled).toBe(true)
    expect(readText(app.root.querySelector('[data-pantry-offline]'))).toBe('The pantry needs a connection.')
  })

  describe('while others change it', () => {
    async function openConnectedApp() {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
      useLiveStore().connect(() => Promise.resolve(householdId))
      await vi.waitFor(() => expect(useLiveStore().live).toBe(true))
      await new Promise((done) => setTimeout(done, 50))
      return { app, hub: hubs[0]!, before: reads(app) }
    }

    it('reads again once for a notice of a newer version, and not for one it already holds', async () => {
      const { app, hub, before } = await openConnectedApp()
      pantry = { locations: [makeFreezer([makePeas(), { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Low' }]), makeCupboard()], version: 4 }

      hub.emit({ entity: 'pantry', version: 4 })

      await vi.waitFor(() => expect(row(app, 'flour')).not.toBeNull())
      expect(reads(app)).toBe(before + 1)

      hub.emit({ entity: 'pantry', version: 4 })
      hub.emit({ entity: 'pantry', version: 2 })
      await new Promise((done) => setTimeout(done, 50))
      expect(reads(app)).toBe(before + 1)
    })

    it('does not read again for the echo of its own change', async () => {
      const { app, hub, before } = await openConnectedApp()

      await choose(app, 'peas', 'Out')
      await vi.waitFor(() => expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Out'))
      hub.emit({ entity: 'pantry', version: Number(pantry.version) })
      await new Promise((done) => setTimeout(done, 50))

      expect(reads(app)).toBe(before)
    })

    it('says changes from others may be late when the connection is down, and Refresh reads again', async () => {
      const { app, before } = await openConnectedApp()
      pantry = { locations: [makeFreezer(), makeCupboard()], version: 9 }

      useLiveStore().late = true

      await vi.waitFor(() => expect(readText(app.root.querySelector('[data-pantry-live-down]'))).toContain('Changes from others may be late.'))
      app.root.querySelector<HTMLButtonElement>('[data-pantry-refresh]')!.click()
      await vi.waitFor(() => expect(row(app, 'peas')).toBeNull())
      expect(reads(app)).toBe(before + 1)
    })
  })
})

describe('an own item', () => {
  const mix = () => ({ id: sid(1), name: 'Frozen peas mix', state: 'Low' as const })
  const ownRow = (app: App) => app.root.querySelector<HTMLElement>('[data-pantry-stock][data-own-item]')

  async function openChooseDialog(app: App) {
    await chooseFromMenu(rowMenu(app, 'Frozen peas mix'), 'Choose a food')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
  }

  const useFlour = async () => {
    const field = findDialog()!.querySelector<HTMLInputElement>('input[type="search"]')!
    type(field, 'flour')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-food-id="flour"]')).not.toBeNull(), { timeout: 2000 })
    findDialog()!.querySelector<HTMLButtonElement>('[data-food-id="flour"] [data-pantry-add-food]')!.click()
  }

  beforeEach(() => {
    pantry = { locations: [makeFreezer([mix()]), makeCupboard()], version: 3 }
  })

  it('is a row like any other, with Choose a food first in its menu', async () => {
    const app = await open()
    await vi.waitFor(() => expect(ownRow(app)).not.toBeNull())
    expect(ownRow(app)!.hasAttribute('data-food-id')).toBe(false)
    expect(readText(ownRow(app)!.querySelector('[data-pantry-stock-name]'))).toBe('Frozen peas mix')

    await openMenu(rowMenu(app, 'Frozen peas mix'))

    expect(findMenuEntries()[0]!.textContent?.trim()).toBe('Choose a food')
  })

  it('has no Choose a food on a food', async () => {
    pantry = { locations: [makeFreezer([makePeas()])], version: 3 }
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

    await openMenu(rowMenu(app, 'Peas'))

    expect(findMenuEntries().map((entry) => entry.textContent?.trim())).not.toContain('Choose a food')
  })

  it('is offered a move to a location that does not hold the same words', async () => {
    pantry = {
      locations: [makeFreezer([mix()]), { ...makeCupboard(), stock: [{ id: sid(2), name: 'frozen  peas mix', state: 'Have' }] }, { id: lid(3), name: 'Shelf', stock: [{ id: sid(3), name: 'Dog food', state: 'Have' }] }],
      version: 3,
    }
    const app = await open()
    await vi.waitFor(() => expect(ownRow(app)).not.toBeNull())

    await openMenu(rowMenu(app, 'Frozen peas mix'))

    expect(findMenuEntries().map((entry) => entry.textContent?.trim()).filter((entry) => entry?.startsWith('Move'))).toEqual(['Move to Shelf'])
  })

  it('becomes the food chosen for it, searching from its words, and focus goes back to the row menu', async () => {
    const app = await open()
    await vi.waitFor(() => expect(ownRow(app)).not.toBeNull())
    await openChooseDialog(app)
    expect(readText(findDialog())).toContain('Food for “Frozen peas mix”')
    expect(findDialog()!.querySelector<HTMLInputElement>('input[type="search"]')!.value).toBe('Frozen peas mix')

    await useFlour()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(sent.link).toEqual({ foodId: 'flour' })
    await vi.waitFor(() => expect(row(app, 'flour')).not.toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(rowMenu(app, 'Flour')))
  })

  it('keeps the dialog open when the food is refused', async () => {
    const app = await open({
      [`PUT ${pantryPath}/stock/${sid(1)}/food`]: () => makeProblemResponse(409, 'pantry-food-already-stocked', 'Already there.'),
    })
    await vi.waitFor(() => expect(ownRow(app)).not.toBeNull())
    await openChooseDialog(app)

    await useFlour()

    await expectToast('already in the location')
    expect(findDialog()).not.toBeNull()
    expect(findDialog()!.querySelector<HTMLInputElement>('input[type="search"]')!.value).toBe('flour')
  })

  it('lists a food the location already holds, and has no row for the words themselves', async () => {
    pantry = { locations: [makeFreezer([mix(), { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Out' }])], version: 3 }
    const app = await open()
    await vi.waitFor(() => expect(ownRow(app)).not.toBeNull())
    await openChooseDialog(app)

    const field = findDialog()!.querySelector<HTMLInputElement>('input[type="search"]')!
    type(field, 'flour')

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-food-id="flour"]')).not.toBeNull(), { timeout: 2000 })
    expect(findDialog()!.querySelector('[data-pantry-typed]')).toBeNull()
  })
})
