import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PantryDetail, ShoppingItemDetail, ShoppingListDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { findMenuButton } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { findDialog, findRequests, readText } from '@/test/queries'
import { household, householdId, makeFraction } from '@/test/recipeFakes'
import { readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { makeMeal, makeWeekPlan } from '@/test/planFakes'

const base = `/api/households/${householdId}`
const listPath = `${base}/shopping-list`
const pantryPath = `${base}/pantry`

const cream: ShoppingItemDetail = {
  id: 'cccccccc-0000-4000-8000-000000000001',
  text: 'Sour cream',
  checked: false,
  foodId: 'sour-cream',
  amount: { parts: [{ quantity: makeFraction(1, 2), unit: 'lb' }], estimate: false },
  contributions: [{ id: 'd1', lineText: 'sour cream', scale: makeFraction(1), recipeId: 'chili', recipeTitle: 'Black bean chili', quantity: makeFraction(1, 2), unit: 'lb' }],
}
const lime: ShoppingItemDetail = {
  id: 'cccccccc-0000-4000-8000-000000000002',
  text: 'Lime',
  checked: false,
  foodId: 'lime',
  amount: { parts: [{ quantity: makeFraction(1) }], estimate: false },
  contributions: [{ id: 'd2', lineText: 'lime', scale: makeFraction(1), quantity: makeFraction(1) }],
}
const amountPath = `${listPath}/items/${cream.id}/amount`

let list: ShoppingListDetail
let pantry: PantryDetail

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const apps: { unmount: () => void }[] = []

const answerList = (...items: ShoppingItemDetail[]) => {
  list = { aisles: items.length > 0 ? [{ aisle: 'DairyAndEggs', items }] : [], version: Number(list.version) + 1 }
  return Response.json(list)
}
const answerChangedAmount = () => answerList({ ...cream, amount: { parts: [{ quantity: makeFraction(1), unit: 'lb' }], estimate: false }, needed: cream.amount }, lime)

async function open(extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(
    '/shopping',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${listPath}`]: () => Response.json(list),
      [`GET ${pantryPath}`]: () => Response.json(pantry),
      [`DELETE ${listPath}/items/${cream.id}`]: () => answerList(lime),
      ...extra,
    },
    true,
  )
  apps.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-item]')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof open>>

async function openPanel(app: App, name = 'Sour cream') {
  findMenuButton(app.root, `More for ${name}`)!.click()
  await vi.waitFor(() => expect(findDialog()?.querySelector('input[name="shopping-item-amount"]')).not.toBeNull())
}

const amountField = () => findDialog()!.querySelector<HTMLInputElement>('input[name="shopping-item-amount"]')!
const submitAmount = () => findDialog()!.querySelector('[data-shopping-amount-form]')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
const pressInPanel = (selector: string) => findDialog()!.querySelector<HTMLButtonElement>(selector)!.click()

function typeAmount(text: string) {
  amountField().value = text
  amountField().dispatchEvent(new Event('input', { bubbles: true }))
}

const rowAmount = (app: App) => readText(app.root.querySelector('[data-food-id="sour-cream"] [data-shopping-amount]'))

beforeEach(async () => {
  list = { aisles: [{ aisle: 'DairyAndEggs', items: [cream, lime] }], version: 1 }
  pantry = { locations: [{ id: 'fridge', name: 'Fridge', stock: [] }], version: 1 }
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  apps.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('one item of the shopping list', () => {
  it('saves a new amount once, then says what was needed, and clearing it goes back', async () => {
    const sent: unknown[] = []
    const app = await open({
      [`PUT ${amountPath}`]: async (request) => {
        sent.push(await request.json())
        return sent.length === 1 ? answerChangedAmount() : answerList(cream, lime)
      },
    })
    await openPanel(app)
    expect(amountField().value).toBe('½ lb')
    expect(findDialog()!.querySelector('[data-shopping-needed]')).toBeNull()

    typeAmount('1 lb')
    submitAmount()
    amountField().dispatchEvent(new FocusEvent('focusout', { bubbles: true }))

    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[data-shopping-needed]'))).toBe('Needed: ½ lb'))
    expect(rowAmount(app)).toBe('1 lb')
    expect(sent).toEqual([{ quantity: makeFraction(1), unit: 'lb' }])

    typeAmount('')
    amountField().dispatchEvent(new FocusEvent('focusout', { bubbles: true }))

    await vi.waitFor(() => expect(amountField().value).toBe('½ lb'))
    expect(sent[1]).toEqual({})
    expect(findDialog()!.querySelector('[data-shopping-needed]')).toBeNull()
  })

  it('says what it cannot read and stays open on Done, and Escape leaves the amount as it was', async () => {
    const app = await open()
    await openPanel(app)

    typeAmount('lots')
    pressInPanel('[data-shopping-done]')

    await vi.waitFor(() => expect(readText(findDialog())).toContain('Enter an amount like 2, 1½ lb or 500 g.'))
    amountField().dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(findRequests(app, 'PUT', amountPath)).toHaveLength(0)
    expect(rowAmount(app)).toBe('½ lb')
  })

  it('names the recipe it is for and takes everything for it off the list', async () => {
    const app = await open({ [`DELETE ${listPath}/recipes/chili`]: () => answerList(lime) })
    await openPanel(app)
    expect(readText(findDialog()!.querySelector('[data-shopping-for] p'))).toBe('Black bean chili')

    pressInPanel('[data-shopping-remove-recipe]')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(findMenuButton(app.root, 'More for Lime')))
  })

  it('takes the item off the list and puts focus on the next row', async () => {
    const app = await open()
    await openPanel(app)

    pressInPanel('[data-shopping-delete]')

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(1))
    await vi.waitFor(() => expect(document.activeElement).toBe(findMenuButton(app.root, 'More for Lime')))
    expect(findRequests(app, 'DELETE', `${listPath}/items/${cream.id}`)).toHaveLength(1)
  })
})

describe('saying we have it already', () => {
  const have = async (app: App) => {
    await openPanel(app)
    pressInPanel('[data-shopping-have]')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(1))
  }

  it('sets a food the pantry has as out to Have and takes it off the list', async () => {
    pantry.locations[0]!.stock.push({ id: 'held', foodId: 'sour-cream', name: 'Sour cream', state: 'Out' })
    let state: unknown = null
    const app = await open({
      [`PUT ${pantryPath}/stock/held/state`]: async (request) => {
        state = await request.json()
        return Response.json({ ...pantry, version: 2 })
      },
    })

    await have(app)

    expect(state).toEqual({ state: 'Have' })
    await vi.waitFor(() => expect(readToasts()).toEqual(['Sour cream is Have in the pantry.']))
  })

  it('puts a food the pantry does not hold in the first place and says where', async () => {
    let sent: unknown = null
    const app = await open({
      [`POST ${pantryPath}/stock`]: async (request) => {
        sent = await request.json()
        return Response.json({ ...pantry, version: 2 })
      },
    })

    await have(app)

    expect(sent).toEqual({ entries: [{ foodId: 'sour-cream', locationId: 'fridge' }] })
    await vi.waitFor(() => expect(readToasts()).toEqual(['Sour cream is in the pantry: Fridge.']))
  })

  it('only takes it off the list when the pantry has no place', async () => {
    pantry = { locations: [], version: 1 }
    const app = await open()

    await have(app)

    await vi.waitFor(() => expect(readToasts()).toEqual(['Sour cream is off the list.']))
  })

  it('leaves it on the list when the pantry refuses', async () => {
    const app = await open({ [`POST ${pantryPath}/stock`]: () => makeProblemResponse(404, 'no-such-pantry-location', 'There is no such location.') })
    await openPanel(app)

    pressInPanel('[data-shopping-have]')

    await vi.waitFor(() => expect(readToasts().join()).toContain('no longer there'))
    expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(2)
    expect(findRequests(app, 'DELETE', `${listPath}/items/${cream.id}`)).toHaveLength(0)
  })
})

describe('the low and out foods on the shopping page', () => {
  it('adds a low food from its chip, which then goes', async () => {
    pantry.locations[0]!.stock.push({ id: 'eggs', foodId: 'egg', name: 'Eggs', state: 'Low' })
    let sent: { text: string } | null = null
    const app = await open({
      [`POST ${listPath}/items`]: async (request) => {
        sent = (await request.json()) as { text: string }
        return answerList(cream, lime, { ...lime, id: 'new', text: 'Eggs', foodId: 'egg' })
      },
    })
    const chip = () => app.root.querySelector<HTMLButtonElement>('[data-shopping-chip]')
    await vi.waitFor(() => expect(chip()).not.toBeNull())
    expect(readText(chip())).toBe('Eggs: low')
    expect(chip()!.getAttribute('aria-label')).toBe('Add eggs, low in the pantry')

    chip()!.click()

    await vi.waitFor(() => expect(chip()).toBeNull())
    expect(sent!.text).toBe('Eggs')
  })
})

describe('the shopping list by dinner', () => {
  it('heads each dinner with its day from the plan, and the panel says the same', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
    const meal = makeMeal('m1', '2026-12-16', { recipeId: 'chili', title: 'Black bean chili' })
    localStorage.setItem('kf-shopping-sort', 'dinner')
    const app = await open({
      [`GET ${base}/week-plans/2026-12-14`]: () => Response.json(makeWeekPlan([meal], '2026-12-14')),
      [`GET ${base}/week-plans/2026-12-21`]: () => Response.json(makeWeekPlan([], '2026-12-21')),
      [`GET ${base}/recipes`]: () => Response.json([]),
    })

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-group="Black bean chili"] [data-shopping-day]'))).toBe('Tonight'))
    expect(readText(app.root.querySelector('[data-group="Everything else"]'))).toContain('Lime')
    await openPanel(app)
    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[data-shopping-for]'))).toContain('Tonight'))
    vi.useRealTimers()
  })
})

describe('an amount changed without a connection', () => {
  const goOffline = (offline: boolean) => {
    vi.stubGlobal('navigator', { ...navigator, onLine: !offline })
    window.dispatchEvent(new Event(offline ? 'offline' : 'online'))
  }
  const waiting = (app: App) => app.root.querySelector('[data-shopping-waiting]')?.getAttribute('data-count')

  async function changeOffline(app: App) {
    goOffline(true)
    await openPanel(app)
    typeAmount('1 lb')
    pressInPanel('[data-shopping-done]')
    await vi.waitFor(() => expect(waiting(app)).toBe('1'))
  }

  it('shows at once, survives a reload and is sent when the connection returns', async () => {
    const sent: unknown[] = []
    const extra: Answers = {
      [`PUT ${amountPath}`]: async (request) => {
        sent.push(await request.json())
        return answerChangedAmount()
      },
    }
    const first = await open(extra)
    await changeOffline(first)
    expect(rowAmount(first)).toBe('1 lb')
    apps.splice(0).forEach((app) => app.unmount())

    const again = await open(extra)
    await vi.waitFor(() => expect(waiting(again)).toBe('1'))
    expect(rowAmount(again)).toBe('1 lb')
    expect(sent).toEqual([])

    goOffline(false)

    await vi.waitFor(() => expect(again.root.querySelector('[data-shopping-waiting]')).toBeNull())
    expect(sent).toEqual([{ quantity: makeFraction(1), unit: 'lb' }])
    expect(rowAmount(again)).toBe('1 lb')
  })

  it('is named when the server refuses it', async () => {
    const app = await open({ [`PUT ${amountPath}`]: () => makeProblemResponse(400, 'shopping-amount-invalid', 'That is not an amount.') })
    await changeOffline(app)

    goOffline(false)

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-shopping-dropped]'))).toContain('Changing the amount of "Sour cream": That is not an amount.'))
    expect(rowAmount(app)).toBe('½ lb')
  })
})
