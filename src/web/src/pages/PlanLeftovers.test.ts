import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail, WeekPlanDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMealMenu, findMealMenuButton, readMenuEntries } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, makeFraction, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const week = `${base}/week-plans/2026-12-14`
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const monday = '2026-12-14'
const tuesday = '2026-12-15'
const wednesday = '2026-12-16'
const thursday = '2026-12-17'
const friday = '2026-12-18'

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
const makeLeftovers = (id: string, day: string, of: string, over: Partial<PlannedMealDetail> = {}) =>
  makeMeal(id, day, 0, { kind: 'Leftovers', leftoversOf: of, sourceDay: tuesday, ...over })
const source = (leftoverIds: string[], over: Partial<PlannedMealDetail> = {}) => makeMeal('m1', tuesday, 0, { leftoverIds, ...over })

let current: WeekPlanDetail
const makeWeekPlan = (meals: PlannedMealDetail[]): WeekPlanDetail => ({ week: monday, eaters: [sam], meals, addedToShoppingAt: null })

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
async function open(extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  return mountRoutedApp(
    '/plan',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/shopping-list`]: () => Response.json({ aisles: [], version: 0 }),
      [`GET ${week}`]: () => Response.json(current),
      ...extra,
    },
    true,
  )
}
type App = Awaited<ReturnType<typeof open>>

const day = (app: App, date: string) => app.root.querySelector<HTMLElement>(`[data-plan-day][data-date="${date}"]`)!
const mealIn = (app: App, date: string, at = 0) => day(app, date).querySelectorAll('[data-planned-meal]')[at]!
const ready = (app: App) => vi.waitFor(() => expect(app.root.querySelector('[data-plan-day]')).not.toBeNull())
const inDialog = (selector: string) => findDialog()!.querySelector<HTMLElement>(selector)!
const choose = (select: HTMLSelectElement, value: string) => {
  select.value = value
  select.dispatchEvent(new Event('change', { bubbles: true }))
}
const heading = () => readText(findDialog()!.querySelector('h2, [role="heading"]'))
const readOptionValues = (selector: string) => [...inDialog(`${selector} select`).querySelectorAll('option')].map((option) => (option as HTMLOptionElement).value)
const posted = (app: App, method: string, path: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)

async function planLeftoversFrom(app: App) {
  await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-meal]')).not.toBeNull())
  await chooseFromMealMenu(mealIn(app, tuesday), 'Plan leftovers')
  await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-leftovers-form]')).not.toBeNull())
}

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  current = makeWeekPlan([])
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('planning leftovers from a planned meal', () => {
  it('offers the meal own day and later days only, fills the new scale with twice the current one and sends it with the leftovers', async () => {
    current = makeWeekPlan([source([])])
    let sent: unknown = null
    const app = await open({
      [`POST ${week}/meals`]: async (request) => {
        sent = await request.json()
        current = makeWeekPlan([source(['l1'], { scale: makeFraction(2) }), makeLeftovers('l1', thursday, 'm1')])
        return Response.json(current)
      },
    })
    await planLeftoversFrom(app)

    expect(readOptionValues('[data-plan-leftovers-day]')).toEqual([tuesday, wednesday, thursday, friday, '2026-12-19', '2026-12-20'])
    expect((inDialog('input[name="scale"]') as HTMLInputElement).value).toBe('2')
    expect(heading()).toBe('Leftovers of Lentil soup')
    expect(readText(inDialog('[data-plan-leftovers-keep-scale]'))).toBe('Leave the scale as it is (1×)')
    expect(readText(inDialog('[data-plan-leftovers-says]'))).toBe('Lentil soup on Tuesday 15 December will be changed to 2×.')
    choose(inDialog('[data-plan-leftovers-day] select') as HTMLSelectElement, thursday)
    inDialog('[data-plan-leftovers-confirm]').click()

    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-meal]')).not.toBeNull())
    expect(sent).toEqual({ day: thursday, kind: 'Leftovers', leftoversOf: 'm1', sourceScale: makeFraction(2) })
    expect(readText(day(app, thursday).querySelector('[data-planned-title]'))).toBe('Leftovers of Lentil soup')
    expect(readText(day(app, thursday).querySelector('[data-planned-leftovers-of]'))).toBe('Cooked on Tuesday')
    expect(readText(day(app, tuesday).querySelector('[data-planned-scale]'))).toBe('2×')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })

  it('offers exactly twice a fractional scale: 3/2 gives 3', async () => {
    current = makeWeekPlan([source([], { scale: makeFraction(3, 2) })])
    const app = await open()
    await planLeftoversFrom(app)
    expect((inDialog('input[name="scale"]') as HTMLInputElement).value).toBe('3')
    expect(readText(inDialog('[data-plan-leftovers-keep-scale]'))).toContain('(1½×)')
  })

  it('sends no source scale when the member leaves the scale as it is, and says so', async () => {
    current = makeWeekPlan([source([])])
    let sent: unknown = null
    const app = await open({
      [`POST ${week}/meals`]: async (request) => {
        sent = await request.json()
        current = makeWeekPlan([source(['l1']), makeLeftovers('l1', wednesday, 'm1')])
        return Response.json(current)
      },
    })
    await planLeftoversFrom(app)

    inDialog('[data-plan-leftovers-keep-scale] [role="checkbox"]').click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-leftovers-says]')).toBeNull())
    expect(findDialog()!.querySelector('input[name="scale"]')).toBeNull()
    inDialog('[data-plan-leftovers-confirm]').click()

    await vi.waitFor(() => expect(sent).not.toBeNull())
    expect(sent).toEqual({ day: wednesday, kind: 'Leftovers', leftoversOf: 'm1' })
    await vi.waitFor(() => expect(readText(day(app, tuesday).querySelector('[data-planned-scale]'))).toBeUndefined())
  })

  it('refuses a scale that is not a whole number or a fraction before asking the server', async () => {
    current = makeWeekPlan([source([])])
    const app = await open()
    await planLeftoversFrom(app)

    app.type(inDialog('input[name="scale"]') as HTMLInputElement, '1 1/2')
    inDialog('[data-plan-leftovers-confirm]').click()

    await vi.waitFor(() => expect(findDialog()!.textContent).toContain('Enter the scale as a whole number or a fraction'))
    expect(posted(app, 'POST', `${week}/meals`)).toHaveLength(0)
  })

  it('says what the server refused in the dialog and leaves the week as it was', async () => {
    current = makeWeekPlan([source([])])
    const app = await open({
      [`POST ${week}/meals`]: () => makeProblemResponse(409, 'leftovers-before-source', 'Leftovers must come on a later day than the meal they are of.'),
    })
    await planLeftoversFrom(app)

    inDialog('[data-plan-leftovers-confirm]').click()

    await expectToast('Leftovers must come on a later day')
    expect(day(app, wednesday).querySelectorAll('[data-planned-meal]')).toHaveLength(0)
  })

  it('has no control on a leftovers meal, on eating out or on a meal whose recipe is gone', async () => {
    current = makeWeekPlan([
      source(['l1']),
      makeLeftovers('l1', thursday, 'm1'),
      makeMeal('m3', wednesday, 0, { kind: 'EatingOut', recipeId: null, title: null }),
      makeMeal('m4', friday, 0, { recipeGone: true }),
    ])
    const app = await open()
    await ready(app)

    const offered = async (date: string) => (await readMenuEntries(findMealMenuButton(mealIn(app, date)))).some((entry) => entry.hasAttribute('data-planned-leftovers'))
    expect(await offered(tuesday)).toBe(true)
    expect(await offered(thursday)).toBe(false)
    expect(await offered(wednesday)).toBe(false)
    expect(await offered(friday)).toBe(false)
  })
})

describe('planning leftovers from Add a meal', () => {
  it('lists the earlier recipe meals, then asks the same scale question', async () => {
    current = makeWeekPlan([source([]), makeMeal('m3', wednesday, 0, { kind: 'EatingOut', recipeId: null, title: null })])
    let sent: unknown = null
    const app = await open({
      [`POST ${week}/meals`]: async (request) => {
        sent = await request.json()
        current = makeWeekPlan([source(['l1'], { scale: makeFraction(2) }), makeLeftovers('l1', thursday, 'm1')])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-plan-add]')).not.toBeNull())

    day(app, thursday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-add-leftovers]')).not.toBeNull())
    inDialog('[data-plan-add-leftovers]').click()
    await vi.waitFor(() => expect(findDialog()!.querySelectorAll('[data-plan-leftovers-source]')).toHaveLength(1))
    expect(heading()).toBe('Leftovers on Thursday 17 December')
    expect(readText(inDialog('[data-plan-leftovers-source]'))).toBe('Lentil soup on Tuesday 15 December')
    expect(inDialog('[data-plan-leftovers-source]').getAttribute('data-meal-id')).toBe('m1')
    inDialog('[data-plan-leftovers-source]').click()

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-leftovers-form]')).not.toBeNull())
    expect(heading()).toBe('Leftovers of Lentil soup on Thursday 17 December')
    expect(findDialog()!.querySelector('[data-plan-leftovers-day]')).toBeNull()
    expect((inDialog('input[name="scale"]') as HTMLInputElement).value).toBe('2')
    inDialog('[data-plan-leftovers-confirm]').click()

    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-meal]')).not.toBeNull())
    expect(sent).toEqual({ day: thursday, kind: 'Leftovers', leftoversOf: 'm1', sourceScale: makeFraction(2) })
  })

  it('does not offer leftovers for a day before every recipe meal, or when only eating out or leftovers come earlier, and says why', async () => {
    current = makeWeekPlan([source(['l1']), makeLeftovers('l1', thursday, 'm1'), makeMeal('m3', monday, 0, { kind: 'EatingOut', recipeId: null, title: null })])
    const app = await open()
    await vi.waitFor(() => expect(day(app, monday).querySelector('[data-plan-add]')).not.toBeNull())

    day(app, monday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-add-eating-out]')).not.toBeNull())

    expect(findDialog()!.querySelector('[data-plan-add-leftovers]')).toBeNull()
    expect(readText(inDialog('[data-plan-leftovers-hint]'))).toBe('Leftovers can be planned for a meal earlier in the same week.')
  })

  it('offers a recipe meal planned on the same day', async () => {
    current = makeWeekPlan([source([])])
    const app = await open()
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-plan-add]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-add-leftovers]')).not.toBeNull())
  })
})

describe('a leftovers meal on the plan', () => {
  it('names its meal and the day it was cooked, links to the recipe and has no scale or Cook link', async () => {
    current = makeWeekPlan([source(['l1'], { scale: makeFraction(2) }), makeLeftovers('l1', thursday, 'm1', { note: 'Packed lunch' })])
    const app = await open()
    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-meal]')).not.toBeNull())

    const row = mealIn(app, thursday)
    expect(row.getAttribute('data-kind')).toBe('Leftovers')
    expect(row.querySelector('[data-planned-photo-empty]')).not.toBeNull()
    expect(readText(row.querySelector('a[data-planned-title]'))).toBe('Leftovers of Lentil soup')
    expect(row.querySelector('a[data-planned-title]')!.getAttribute('href')).toBe(`/recipes/${soupId}`)
    expect(readText(row.querySelector('[data-planned-leftovers-of]'))).toBe('Cooked on Tuesday')
    expect(readText(row.querySelector('[data-planned-note]'))).toBe('Packed lunch')
    expect(row.querySelector('[data-planned-scale]')).toBeNull()
    const entries = await readMenuEntries(findMealMenuButton(row))
    expect(entries.map((entry) => entry.textContent!.trim())).toEqual(['Edit', 'Move', 'Remove'])
  })

  it('edits who is eating and the note, without a scale field', async () => {
    current = makeWeekPlan([source(['l1']), makeLeftovers('l1', thursday, 'm1')])
    let sent: unknown = null
    const app = await open({
      [`PUT ${week}/meals/l1`]: async (request) => {
        sent = await request.json()
        current = makeWeekPlan([source(['l1']), makeLeftovers('l1', thursday, 'm1', { note: 'Cold' })])
        return Response.json(current)
      },
    })
    await ready(app)

    await chooseFromMealMenu(mealIn(app, thursday), 'Edit')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-edit-form]')).not.toBeNull())
    expect(findDialog()!.querySelector('input[name="scale"]')).toBeNull()
    app.type(inDialog('input[name="note"]') as HTMLInputElement, 'Cold')
    ;(inDialog('[data-plan-edit-save]') as HTMLButtonElement).click()

    await vi.waitFor(() => expect(readText(day(app, thursday).querySelector('[data-planned-note]'))).toBe('Cold'))
    expect(sent).toEqual({ scale: makeFraction(1), eaterIds: [sam.id], note: 'Cold' })
  })

  it('says the recipe is gone for both meals and offers only Remove on the leftovers', async () => {
    current = makeWeekPlan([source(['l1'], { recipeGone: true }), makeLeftovers('l1', thursday, 'm1', { recipeGone: true })])
    const app = await open()
    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-gone]')).not.toBeNull())

    const row = mealIn(app, thursday)
    expect(readText(row.querySelector('[data-planned-title]'))).toBe('Leftovers of Lentil soup')
    expect(row.querySelector('a')).toBeNull()
    const entries = await readMenuEntries(findMealMenuButton(row))
    expect(entries.map((entry) => entry.textContent!.trim())).toEqual(['Remove'])
    expect(day(app, tuesday).querySelector('[data-planned-gone]')).not.toBeNull()
  })
})

describe('moving a meal with leftovers', () => {
  it('offers leftovers only the source day and later, and only places after the source on its day', async () => {
    current = makeWeekPlan([source(['l1']), makeMeal('m2', tuesday, 1, { title: 'Soda bread' }), makeLeftovers('l1', thursday, 'm1')])
    const app = await open()
    await ready(app)

    await chooseFromMealMenu(mealIn(app, thursday), 'Move')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-move-form]')).not.toBeNull())

    expect(readOptionValues('[data-plan-move-day]')).toEqual([tuesday, wednesday, thursday, friday, '2026-12-19', '2026-12-20'])
    choose(inDialog('[data-plan-move-day] select') as HTMLSelectElement, tuesday)
    await vi.waitFor(() => expect(readOptionValues('[data-plan-move-position]')).toEqual(['1', '2']))
    expect(readText(inDialog('[data-plan-move-position] select option'))).toBe('After Lentil soup')
  })

  it('offers the source only days up to its first leftovers and places before them', async () => {
    current = makeWeekPlan([source(['l1']), makeLeftovers('l1', thursday, 'm1'), makeMeal('m2', thursday, 1, { title: 'Soda bread' })])
    const app = await open()
    await ready(app)

    await chooseFromMealMenu(mealIn(app, tuesday), 'Move')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-move-form]')).not.toBeNull())

    expect(readOptionValues('[data-plan-move-day]')).toEqual([monday, tuesday, wednesday, thursday])
    choose(inDialog('[data-plan-move-day] select') as HTMLSelectElement, thursday)
    await vi.waitFor(() => expect(readOptionValues('[data-plan-move-position]')).toEqual(['0']))
  })

  it('shows the server refusal in the dialog and keeps the plan as it was', async () => {
    current = makeWeekPlan([source(['l1']), makeLeftovers('l1', thursday, 'm1')])
    const app = await open({
      [`PUT ${week}/meals/l1/place`]: () =>
        makeProblemResponse(409, 'leftovers-before-source', 'Leftovers must come on a later day than the meal they are of, or later on the same day.'),
    })
    await ready(app)

    await chooseFromMealMenu(mealIn(app, thursday), 'Move')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-move-form]')).not.toBeNull())
    ;(inDialog('[data-plan-move-confirm]') as HTMLButtonElement).click()

    await expectToast('Leftovers must come on a later day')
    expect(day(app, thursday).querySelectorAll('[data-planned-meal]')).toHaveLength(1)
  })
})

describe('removing a meal with leftovers', () => {
  it('asks first, says how many leftovers go with it and removes nothing until confirmed', async () => {
    current = makeWeekPlan([source(['l1', 'l2']), makeLeftovers('l1', thursday, 'm1'), makeLeftovers('l2', friday, 'm1')])
    const app = await open({
      [`DELETE ${week}/meals/m1`]: () => {
        current = makeWeekPlan([])
        return Response.json(current)
      },
    })
    await ready(app)

    await chooseFromMealMenu(mealIn(app, tuesday), 'Remove')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-remove-confirm]')).not.toBeNull())

    expect(readText(inDialog('[data-plan-remove-confirm]'))).toBe('Its 2 leftovers go with it: Thursday 17 December, Friday 18 December.')
    expect(posted(app, 'DELETE', `${week}/meals/m1`)).toHaveLength(0)
    inDialog('[data-plan-remove-confirm-yes]').click()

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-planned-meal]')).toHaveLength(0))
    expect(posted(app, 'DELETE', `${week}/meals/m1`)).toHaveLength(1)
  })

  it('keeps everything when the member backs out', async () => {
    current = makeWeekPlan([source(['l1']), makeLeftovers('l1', thursday, 'm1')])
    const app = await open()
    await ready(app)

    await chooseFromMealMenu(mealIn(app, tuesday), 'Remove')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-remove-confirm]')).not.toBeNull())
    expect(readText(inDialog('[data-plan-remove-confirm]'))).toContain('Its 1 leftover goes with it')
    ;[...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes('Keep it'))!.click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(posted(app, 'DELETE', `${week}/meals/m1`)).toHaveLength(0)
    expect(app.root.querySelectorAll('[data-planned-meal]')).toHaveLength(2)
  })

  it('removes leftovers at once, without a question', async () => {
    current = makeWeekPlan([source(['l1']), makeLeftovers('l1', thursday, 'm1')])
    const app = await open({
      [`DELETE ${week}/meals/l1`]: () => {
        current = makeWeekPlan([source([])])
        return Response.json(current)
      },
    })
    await ready(app)

    await chooseFromMealMenu(mealIn(app, thursday), 'Remove')

    await vi.waitFor(() => expect(day(app, thursday).querySelectorAll('[data-planned-meal]')).toHaveLength(0))
    expect(document.body.querySelector('[data-plan-remove-confirm]')).toBeNull()
  })
})

describe('the shopping dialog', () => {
  it('lists the recipe meal only, not its leftovers', async () => {
    current = makeWeekPlan([source(['l1'], { scale: makeFraction(2) }), makeLeftovers('l1', thursday, 'm1')])
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector<HTMLButtonElement>('[data-plan-shop]')!.disabled).toBe(false))

    app.root.querySelector<HTMLButtonElement>('[data-plan-shop]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-shop-dialog]')).not.toBeNull())

    const rows = [...findDialog()!.querySelectorAll('[data-plan-shop-meal]')]
    expect(rows.map((row) => row.getAttribute('data-meal-id'))).toEqual(['m1'])
    expect(readText(rows[0])).toContain('2×')
  })
})

describe('offline', () => {
  it('switches the new controls off', async () => {
    current = makeWeekPlan([source(['l1']), makeLeftovers('l1', thursday, 'm1')])
    const app = await open()
    await ready(app)

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(day(app, tuesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.disabled).toBe(true))
    const entries = await readMenuEntries(findMealMenuButton(mealIn(app, tuesday)))
    const state = Object.fromEntries(entries.map((entry) => [entry.textContent!.trim(), entry.getAttribute('aria-disabled') === 'true']))
    expect(state).toEqual({ Cook: false, 'Plan leftovers': true, Edit: true, Move: true, Remove: true })
  })
})
