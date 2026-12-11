import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail, ShoppingListDetail, WeekAddedToShoppingListDetail, WeekPlanDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, problem } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const weekPath = `${base}/week-plans/2026-12-14`
const frac = (numerator: number, denominator = 1) => ({ numerator, denominator })
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const breadId = '55555555-0000-4000-8000-000000000001'

const meal = (id: string, day: string, position: number, over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id,
  day,
  position,
  kind: 'Recipe',
  recipeGone: false,
  scale: frac(1),
  eaterIds: [sam.id],
  everyone: true,
  foodConflicts: [],
  outcome: { kind: 'None' },
  recipeId: soupId,
  title: 'Lentil soup',
  ...over,
})
const bread = (id: string, day: string, over: Partial<PlannedMealDetail> = {}) =>
  meal(id, day, 0, { recipeId: breadId, title: 'Soda bread', ...over })

const tuesday = '2026-12-15'
const thursday = '2026-12-17'
const friday = '2026-12-18'
const saturday = '2026-12-19'

const plan = (meals: PlannedMealDetail[], addedToShoppingAt: string | null = null): WeekPlanDetail => ({
  week: '2026-12-14',
  eaters: [sam],
  meals,
  addedToShoppingAt,
  householdAvoidsFoods: false,
})
const listWith = (...recipeIds: string[]): ShoppingListDetail => ({
  version: 4,
  aisles: [
    {
      aisle: 'Pantry',
      items: recipeIds.map((recipeId, at) => ({
        id: `item-${at}`,
        text: 'Flour',
        checked: false,
        amount: { parts: [], estimate: false },
        contributions: [{ id: `c-${at}`, lineText: '1 cup flour', scale: frac(1), recipeId, recipeTitle: 'x', quantity: frac(1), unit: 'cup' }],
      })),
    },
  ],
})

let current: WeekPlanDetail
let onList: ShoppingListDetail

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
      ...extra,
    },
    true,
  )
}

const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const shopButton = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector<HTMLButtonElement>('[data-plan-shop]')!
const mealBox = (id: string) => dialog()!.querySelector<HTMLElement>(`[data-plan-shop-meal][data-meal-id="${id}"] [role="checkbox"]`)!
const confirm = () => dialog()!.querySelector<HTMLButtonElement>('[data-plan-shop-confirm]')!
const ticks = () => [...dialog()!.querySelectorAll('[data-plan-shop-meal]')].map((box) => box.querySelector('[role="checkbox"]')!.getAttribute('aria-checked') === 'true')

async function openDialog(app: Awaited<ReturnType<typeof open>>) {
  await vi.waitFor(() => expect(shopButton(app).disabled).toBe(false))
  shopButton(app).click()
  await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-shop-dialog]')).not.toBeNull())
  await vi.waitFor(() => expect(dialog()!.textContent).not.toContain('Checking what is on the shopping list'))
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
    current = plan([meal('m1', friday, 0, { kind: 'EatingOut', recipeId: null, title: null }), meal('m2', friday, 1, { recipeGone: true })])
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-shop]')).not.toBeNull())

    expect(shopButton(app).disabled).toBe(true)
    expect(text(app.root.querySelector('[data-plan-shop-reason]'))).toContain('no recipe to add')
  })

  it('is off with the reason when nothing is planned', async () => {
    current = plan([])
    const empty = await open()
    await vi.waitFor(() => expect(empty.root.querySelector('[data-plan-empty]')).not.toBeNull())
    expect(shopButton(empty).disabled).toBe(true)
    expect(empty.root.querySelector('[data-plan-shop-reason]')).not.toBeNull()
  })

  it('is off with the reason while offline', async () => {
    current = plan([meal('m1', friday, 0)])
    const app = await open()
    await vi.waitFor(() => expect(shopButton(app).disabled).toBe(false))

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(shopButton(app).disabled).toBe(true))
    expect(text(app.root.querySelector('[data-plan-shop-reason]'))).toBe('Adding the week to the shopping list needs a connection.')
  })

  it('lists the recipe meals by day, unticks the days before today and leaves out eating out and deleted recipes', async () => {
    current = plan([
      meal('m1', tuesday, 0),
      bread('m2', thursday),
      meal('m3', thursday, 1, { kind: 'EatingOut', recipeId: null, title: null }),
      meal('m4', friday, 0, { recipeGone: true }),
    ])
    const app = await open()
    await openDialog(app)

    const days = [...dialog()!.querySelectorAll('[data-plan-shop-day]')].map((day) => day.getAttribute('data-date'))
    expect(days).toEqual([tuesday, thursday])
    expect([...dialog()!.querySelectorAll('[data-plan-shop-meal]')].map((box) => box.getAttribute('data-meal-id'))).toEqual(['m1', 'm2'])
    expect(ticks()).toEqual([false, true])
  })

  it('sends only the ticked meals and, when it is done, says how many recipes went on with a link to the list', async () => {
    current = plan([meal('m1', tuesday, 0), bread('m2', thursday), bread('m3', friday)])
    let sent: unknown = null
    const answer: WeekAddedToShoppingListDetail = {
      recipesAdded: 1,
      replacedRecipeIds: [],
      shoppingListVersion: 5,
      week: plan([meal('m1', tuesday, 0), bread('m2', thursday), bread('m3', friday)], '2026-12-16T14:05:00Z'),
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

    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-shop-done]')).not.toBeNull())
    expect(sent).toEqual({ mealIds: ['m2'] })
    expect(text(dialog()!.querySelector('[data-plan-shop-done]'))).toContain('Added 1 recipe to the shopping list.')
    expect(dialog()!.querySelector<HTMLAnchorElement>('[data-plan-shop-link]')!.getAttribute('href')).toBe('/shopping')
  })

  it('says a recipe planned more than once goes on once at the exact sum of its scales', async () => {
    current = plan([meal('m1', friday, 0), meal('m2', saturday, 0, { scale: frac(2) }), bread('m3', saturday)])
    const app = await open()
    await openDialog(app)

    const totals = [...dialog()!.querySelectorAll('[data-plan-shop-total]')]
    expect(totals).toHaveLength(1)
    expect(text(totals[0])).toBe('Lentil soup is planned 2 times. It goes on once, at 3×.')

    mealBox('m2').click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-shop-total]')).toBeNull())
  })

  it('names the recipes that are already on the list and will have their share replaced', async () => {
    onList = listWith(breadId)
    current = plan([meal('m1', friday, 0), bread('m2', saturday)])
    const app = await open()
    await openDialog(app)

    await vi.waitFor(() => expect(dialog()!.querySelectorAll('[data-plan-shop-replaces]')).toHaveLength(1))
    expect(text(dialog()!.querySelector('[data-plan-shop-replaces]'))).toContain('Soda bread is already on the list. Its share will be replaced')
    expect(dialog()!.querySelector('[data-plan-shop-replaces]')!.getAttribute('data-recipe-id')).toBe(breadId)
  })

  it('turns the confirm button off when nothing is ticked', async () => {
    current = plan([meal('m1', tuesday, 0)])
    const app = await open()
    await openDialog(app)

    expect(ticks()).toEqual([false])
    expect(confirm().disabled).toBe(true)
    mealBox('m1').click()
    await vi.waitFor(() => expect(confirm().disabled).toBe(false))
  })

  it('shows the refusal in the dialog and keeps it open', async () => {
    current = plan([meal('m1', friday, 0)])
    const app = await open({
      [`POST ${weekPath}/shopping-list`]: () => problem(404, 'no-such-planned-meal', 'There is no meal with that id planned in that week of this household.'),
    })
    await openDialog(app)

    confirm().click()

    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-problem]')).not.toBeNull())
    expect(dialog()!.querySelector('[data-plan-shop-done]')).toBeNull()
  })

  it('shows when the week was added to the list, and keeps showing it after a reload', async () => {
    current = plan([meal('m1', friday, 0)], '2026-12-16T14:05:00Z')
    const app = await open()

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-shopped]')).not.toBeNull())
    expect(text(app.root.querySelector('[data-plan-shopped]'))).toMatch(/^Added to the shopping list on Wednesday 16 December at \d\d:\d\d\.$/)
  })

  it('shows no added line for a week that was never added', async () => {
    current = plan([meal('m1', friday, 0)])
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-shop]')).not.toBeNull())

    expect(app.root.querySelector('[data-plan-shopped]')).toBeNull()
  })
})
