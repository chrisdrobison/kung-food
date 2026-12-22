import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PantryDetail, PlannedMealDetail, ShoppingListDetail, WeekAddedToShoppingListDetail, WeekPlanDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, makeFraction, soupId } from '@/test/recipeFakes'
import { readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const weekPath = `${base}/week-plans/2026-12-14`
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const breadId = '55555555-0000-4000-8000-000000000001'

const makeMeal = (id: string, day: string, position: number, over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id,
  day,
  position,
  kind: 'Recipe',
  recipeGone: false,
  scale: makeFraction(1),
  eaterIds: [sam.id],
  everyone: true,
  foodConflicts: [],
  outcome: { kind: 'None' },
  recipeId: soupId,
  title: 'Lentil soup',
  ...over,
})
const makeBread = (id: string, day: string, over: Partial<PlannedMealDetail> = {}) =>
  makeMeal(id, day, 0, { recipeId: breadId, title: 'Soda bread', ...over })

const tuesday = '2026-12-15'
const thursday = '2026-12-17'
const friday = '2026-12-18'
const saturday = '2026-12-19'

const makeWeekPlan = (meals: PlannedMealDetail[], addedToShoppingAt: string | null = null): WeekPlanDetail => ({
  week: '2026-12-14',
  eaters: [sam],
  meals,
  addedToShoppingAt,
})
const makeListWith = (...recipeIds: string[]): ShoppingListDetail => ({
  version: 4,
  aisles: [
    {
      aisle: 'Pantry',
      items: recipeIds.map((recipeId, at) => ({
        id: `item-${at}`,
        text: 'Flour',
        checked: false,
        amount: { parts: [], estimate: false },
        contributions: [{ id: `c-${at}`, lineText: '1 cup flour', scale: makeFraction(1), recipeId, recipeTitle: 'x', quantity: makeFraction(1), unit: 'cup' }],
      })),
    },
  ],
})

let current: WeekPlanDetail
let onList: ShoppingListDetail

const makeStock = (foodId: string, name: string, state: 'Have' | 'Low' | 'Out') => ({ id: `s-${foodId}`, foodId, name, state })
const makePantryWith = (...stocks: ReturnType<typeof makeStock>[]): PantryDetail => ({ locations: [{ id: 'l1', name: 'Cupboard', stock: stocks }], version: 3 })

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
async function open(extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  return mountRoutedApp(
    '/plan',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${weekPath}`]: () => Response.json(current),
      [`GET ${base}/shopping-list`]: () => Response.json(onList),
      [`GET ${base}/pantry`]: () => Response.json(makePantryWith(makeStock('rice', 'Rice', 'Have'))),
      ...extra,
    },
    true,
  )
}

const shopButton = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector<HTMLButtonElement>('[data-plan-shop]')!
const mealBox = (id: string) => findDialog()!.querySelector<HTMLElement>(`[data-plan-shop-meal][data-meal-id="${id}"] [role="checkbox"]`)!
const confirm = () => findDialog()!.querySelector<HTMLButtonElement>('[data-plan-shop-confirm]')!
const leaveOutBox = () => findDialog()!.querySelector<HTMLElement>('[data-plan-shop-pantry] [role="checkbox"]')
const ticks = () => [...findDialog()!.querySelectorAll('[data-plan-shop-meal]')].map((box) => box.querySelector('[role="checkbox"]')!.getAttribute('aria-checked') === 'true')

async function openDialog(app: Awaited<ReturnType<typeof open>>) {
  await vi.waitFor(() => expect(shopButton(app).disabled).toBe(false))
  shopButton(app).click()
  await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-shop-dialog]')).not.toBeNull())
  await vi.waitFor(() => expect(findDialog()!.textContent).not.toContain('Checking what is on the shopping list'))
  await vi.waitFor(() => expect(findDialog()!.querySelector('[data-pantry-read="true"]')).not.toBeNull())
}

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  onList = { aisles: [], version: 0 }
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('adding the week to the shopping list', () => {
  it('is off with the reason when the week has only eating out and a deleted recipe', async () => {
    current = makeWeekPlan([makeMeal('m1', friday, 0, { kind: 'EatingOut', recipeId: null, title: null }), makeMeal('m2', friday, 1, { recipeGone: true })])
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-shop]')).not.toBeNull())

    expect(shopButton(app).disabled).toBe(true)
    expect(readText(app.root.querySelector('[data-plan-shop-reason]'))).toContain('no recipe to add')
  })

  it('is off with the reason when nothing is planned', async () => {
    current = makeWeekPlan([])
    const empty = await open()
    await vi.waitFor(() => expect(empty.root.querySelector('[data-plan-day]')).not.toBeNull())
    expect(shopButton(empty).disabled).toBe(true)
    expect(readText(empty.root.querySelector('[data-plan-shop-reason]'))).toBe('This week has no recipe to add.')
  })

  it('is off with the reason while offline', async () => {
    current = makeWeekPlan([makeMeal('m1', friday, 0)])
    const app = await open()
    await vi.waitFor(() => expect(shopButton(app).disabled).toBe(false))

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(shopButton(app).disabled).toBe(true))
    expect(app.root.querySelector('[data-plan-shop-reason]')).toBeNull()
    expect(readText(app.root.querySelector('[data-plan-offline]'))).toBe('Offline: this is the week as last read, and changing it needs a connection.')
    expect(shopButton(app).getAttribute('aria-describedby')).toBe('plan-offline-note')
  })

  it('lists the recipe meals by day, unticks the days before today and leaves out eating out and deleted recipes', async () => {
    current = makeWeekPlan([
      makeMeal('m1', tuesday, 0),
      makeBread('m2', thursday),
      makeMeal('m3', thursday, 1, { kind: 'EatingOut', recipeId: null, title: null }),
      makeMeal('m4', friday, 0, { recipeGone: true }),
    ])
    const app = await open()
    await openDialog(app)

    const days = [...findDialog()!.querySelectorAll('[data-plan-shop-day]')].map((day) => day.getAttribute('data-date'))
    expect(days).toEqual([tuesday, thursday])
    expect([...findDialog()!.querySelectorAll('[data-plan-shop-meal]')].map((box) => box.getAttribute('data-meal-id'))).toEqual(['m1', 'm2'])
    expect(ticks()).toEqual([false, true])
  })

  it('sends only the ticked meals and, when it is done, says how many recipes went on with a link to the list', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0), makeBread('m2', thursday), makeBread('m3', friday)])
    let sent: unknown = null
    const answer: WeekAddedToShoppingListDetail = {
      recipesAdded: 1,
      replacedRecipeIds: [],
      shoppingListVersion: 5,
      week: makeWeekPlan([makeMeal('m1', tuesday, 0), makeBread('m2', thursday), makeBread('m3', friday)], '2026-12-16T14:05:00Z'),
      leftOut: [],
    }
    const app = await open({
      [`POST ${weekPath}/shopping-list`]: async (request) => {
        sent = await request.json()
        return Response.json(answer)
      },
    })
    await openDialog(app)

    mealBox('m3').click()
    await vi.waitFor(() => expect(ticks()).toEqual([false, true, false]))
    confirm().click()

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-shop-done]')).not.toBeNull())
    expect(sent).toEqual({ mealIds: ['m2'], leaveOutPantry: true })
    expect(readText(findDialog()!.querySelector('[data-plan-shop-done]'))).toContain('Added 1 recipe to the shopping list.')
    expect(findDialog()!.querySelector<HTMLAnchorElement>('[data-plan-shop-link]')!.getAttribute('href')).toBe('/shopping')
  })

  it('says a recipe planned more than once goes on once at the exact sum of its scales', async () => {
    current = makeWeekPlan([makeMeal('m1', friday, 0), makeMeal('m2', saturday, 0, { scale: makeFraction(2) }), makeBread('m3', saturday)])
    const app = await open()
    await openDialog(app)

    const totals = [...findDialog()!.querySelectorAll('[data-plan-shop-total]')]
    expect(totals).toHaveLength(1)
    expect(readText(totals[0])).toBe('Lentil soup is planned 2 times and goes on once, at 3×.')

    mealBox('m2').click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-shop-total]')).toBeNull())
  })

  it('names the recipes that are already on the list and will have their share replaced', async () => {
    onList = makeListWith(breadId)
    current = makeWeekPlan([makeMeal('m1', friday, 0), makeBread('m2', saturday)])
    const app = await open()
    await openDialog(app)

    await vi.waitFor(() => expect(findDialog()!.querySelectorAll('[data-plan-shop-replaces]')).toHaveLength(1))
    expect(readText(findDialog()!.querySelector('[data-plan-shop-replaces]'))).toContain('Soda bread is already on the list: its share is replaced')
    expect(findDialog()!.querySelector('[data-plan-shop-replaces]')!.getAttribute('data-recipe-id')).toBe(breadId)
  })

  it('turns the confirm button off when nothing is ticked', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0)])
    const app = await open()
    await openDialog(app)

    expect(ticks()).toEqual([false])
    expect(confirm().disabled).toBe(true)
    mealBox('m1').click()
    await vi.waitFor(() => expect(confirm().disabled).toBe(false))
  })

  it('shows the refusal in the dialog and keeps it open', async () => {
    current = makeWeekPlan([makeMeal('m1', friday, 0)])
    const app = await open({
      [`POST ${weekPath}/shopping-list`]: () => makeProblemResponse(404, 'no-such-planned-meal', 'There is no meal with that id planned in that week of this household.'),
    })
    await openDialog(app)

    confirm().click()

    await vi.waitFor(() => expect(readToasts()).toHaveLength(1))
    expect(findDialog()!.querySelector('[data-plan-shop-done]')).toBeNull()
  })

  describe('leaving out what the pantry has', () => {
    const answerWith = (leftOut: { name: string; low: boolean }[]): WeekAddedToShoppingListDetail => ({
      recipesAdded: 1,
      replacedRecipeIds: [],
      shoppingListVersion: 5,
      week: makeWeekPlan([makeMeal('m1', friday, 0)], '2026-12-16T14:05:00Z'),
      leftOut,
    })
    const makeFood = (name: string) => ({ name, low: false })
    let sent: unknown
    const buildShopAnswerRoutes = (answer: WeekAddedToShoppingListDetail): Answers => ({
      [`POST ${weekPath}/shopping-list`]: async (request) => {
        sent = await request.json()
        return Response.json(answer)
      },
    })
    const sentence = () => readText(findDialog()!.querySelector('[data-plan-shop-left-out]'))
    async function addWeek(app: Awaited<ReturnType<typeof open>>) {
      await openDialog(app)
      confirm().click()
      await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-shop-done]')).not.toBeNull())
    }

    beforeEach(() => {
      sent = null
      current = makeWeekPlan([makeMeal('m1', friday, 0)])
    })

    it('shows a ticked box with its explanation when the pantry holds a food that is not out, and asks to leave the pantry out', async () => {
      const app = await open(buildShopAnswerRoutes(answerWith([])))
      await openDialog(app)

      await vi.waitFor(() => expect(leaveOutBox()).not.toBeNull())
      expect(readText(findDialog()!.querySelector('[data-plan-shop-pantry]'))).toContain('Leave out what the pantry has')
      expect(leaveOutBox()!.getAttribute('aria-checked')).toBe('true')
      findDialog()!.querySelector<HTMLButtonElement>('[data-plan-shop-pantry] [data-info]')!.click()
      await vi.waitFor(() =>
        expect(readText(document.body.querySelector('[data-info-content]'))).toBe('So you do not buy what you already have. Foods in your pantry stay off the list. So do staples such as salt and oil, unless your pantry says they are out. It does not check that you have enough, and ingredients of a linked recipe go on the list even if you have them.'),
      )

      confirm().click()
      await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-shop-done]')).not.toBeNull())
      expect(sent).toEqual({ mealIds: ['m1'], leaveOutPantry: true })
    })

    it('asks to leave nothing out when the box is unticked', async () => {
      const app = await open(buildShopAnswerRoutes(answerWith([])))
      await openDialog(app)
      await vi.waitFor(() => expect(leaveOutBox()).not.toBeNull())

      leaveOutBox()!.click()
      await vi.waitFor(() => expect(leaveOutBox()!.getAttribute('aria-checked')).toBe('false'))
      confirm().click()

      await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-shop-done]')).not.toBeNull())
      expect(sent).toEqual({ mealIds: ['m1'], leaveOutPantry: false })
    })

    it('has no box, and asks to leave nothing out, when every food in the pantry is out', async () => {
      const app = await open({ ...buildShopAnswerRoutes(answerWith([])), [`GET ${base}/pantry`]: () => Response.json(makePantryWith(makeStock('rice', 'Rice', 'Out'))) })
      await addWeek(app)

      expect(app.requests.some((r) => r.method === 'GET' && r.url.endsWith('/pantry'))).toBe(true)
      expect(sent).toEqual({ mealIds: ['m1'], leaveOutPantry: false })
    })

    it('has no box, and asks to leave nothing out, when the pantry cannot be read', async () => {
      const app = await open({ ...buildShopAnswerRoutes(answerWith([])), [`GET ${base}/pantry`]: () => makeProblemResponse(500, 'unexpected', 'Something went wrong.') })
      await addWeek(app)

      expect(findDialog()!.querySelector('[data-plan-shop-pantry]')).toBeNull()
      expect(sent).toEqual({ mealIds: ['m1'], leaveOutPantry: false })
    })

    it('names what was left out, in the pantry, with low foods marked', async () => {
      const app = await open(buildShopAnswerRoutes(answerWith([{ name: 'Rice', low: true }, makeFood('Eggs'), makeFood('Butter')])))
      await addWeek(app)

      expect(sentence()).toBe('Left out, in the pantry: rice (low), eggs, butter.')
      expect(readText(findDialog()!.querySelector('[data-plan-shop-done]'))).toContain('Added 1 recipe to the shopping list.')
    })

    it('names at most eight foods, then how many more', async () => {
      const names = ['A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K']
      const app = await open(buildShopAnswerRoutes(answerWith(names.map(makeFood))))
      await addWeek(app)

      expect(sentence()).toBe('Left out, in the pantry: a, b, c, d, e, f, g, h, and 3 more.')
    })

    it('names nine foods as eight and one more', async () => {
      const app = await open(buildShopAnswerRoutes(answerWith(['A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I'].map(makeFood))))
      await addWeek(app)

      expect(sentence()).toBe('Left out, in the pantry: a, b, c, d, e, f, g, h, and 1 more.')
    })

    it('says nothing of the pantry when nothing was left out', async () => {
      const app = await open(buildShopAnswerRoutes(answerWith([])))
      await addWeek(app)

      expect(findDialog()!.querySelector('[data-plan-shop-left-out]')).toBeNull()
    })
  })
})
