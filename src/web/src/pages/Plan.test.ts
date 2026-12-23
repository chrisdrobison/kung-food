import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail, WeekPlanDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMealMenu, findMealMenuButton, readMenuEntries } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, makeFraction, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const week = (monday: string) => `${base}/week-plans/${monday}`
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const robin = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Robin' }
const photo = {
  state: 'Ready' as const,
  width: 800,
  height: 600,
  placeholder: null,
  version: 'v1',
  variants: [{ edge: 640, width: 640, height: 480 }],
  failureReason: null,
}
const breadId = '55555555-0000-4000-8000-000000000001'

const makeRecipeItem = (id: string, title: string) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] })

const makeMeal = (id: string, day: string, position: number, over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id,
  day,
  position,
  kind: 'Recipe',
  recipeGone: false,
  scale: makeFraction(1),
  eaterIds: [sam.id, robin.id],
  everyone: true,
  foodConflicts: [],
  outcome: { kind: 'None' },
  recipeId: soupId,
  title: 'Lentil soup',
  ...over,
})

const monday = '2026-12-14'
const tuesday = '2026-12-15'
const wednesday = '2026-12-16'
const friday = '2026-12-18'

let current: WeekPlanDetail
const makeWeekPlan = (meals: PlannedMealDetail[], date = monday, addedToShoppingAt: string | null = null): WeekPlanDetail => ({
  week: date,
  eaters: [sam, robin],
  meals,
  addedToShoppingAt,
})

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: () => Response.json([makeRecipeItem(soupId, 'Lentil soup'), makeRecipeItem(breadId, 'Soda bread')]),
  [`GET ${week(monday)}`]: () => Response.json(current),
  [`GET ${week('2026-12-21')}`]: () => Response.json(makeWeekPlan([], '2026-12-21')),
  [`GET ${week('2026-12-07')}`]: () => Response.json(makeWeekPlan([], '2026-12-07')),
  ...extra,
})

async function open(path: string, extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  return mountRoutedApp(path, buildAnswerRoutes(extra), true)
}

const inDialog = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes(label)) as HTMLButtonElement
const day = (app: Awaited<ReturnType<typeof open>>, date: string) => app.root.querySelector<HTMLElement>(`[data-plan-day][data-date="${date}"]`)!
const findAllTitles = (element: Element) => [...element.querySelectorAll('[data-planned-title]')].map(readText)
const ready = (app: Awaited<ReturnType<typeof open>>) => vi.waitFor(() => expect(app.root.querySelector('[data-plan-day]')).not.toBeNull())
const mealIn = (app: Awaited<ReturnType<typeof open>>, date: string, at = 0) => day(app, date).querySelectorAll('[data-planned-meal]')[at]!
const findPostedRequests = (app: Awaited<ReturnType<typeof open>>, method: string, path: string) =>
  app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)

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

describe('the plan page', () => {
  it('shows the current week by the device date, seven days with today marked', async () => {
    const app = await open('/plan')
    await ready(app)

    expect(app.root.querySelector('[data-plan-week]')!.getAttribute('data-week')).toBe(monday)
    const days = [...app.root.querySelectorAll('[data-plan-day]')]
    expect(days.map((d) => d.getAttribute('data-date'))).toEqual([
      '2026-12-14', '2026-12-15', '2026-12-16', '2026-12-17', '2026-12-18', '2026-12-19', '2026-12-20',
    ])
    expect(days.filter((d) => d.hasAttribute('data-today')).map((d) => d.getAttribute('data-date'))).toEqual([wednesday])
    expect(readText(app.root.querySelector('[data-plan-week-title]'))).toBe('Plan, 14 to 20 December 2026')
    expect(readText(day(app, wednesday).querySelector('[data-plan-today]'))).toBe('Today')
    expect(day(app, wednesday).querySelector('h2')!.textContent).toContain('Wednesday 16 December')
    expect(app.root.querySelector('[data-planned-meal]')).toBeNull()
  })

  it('shows one filled button, Suggest meals, and the other actions quiet or in a menu', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0)])
    const app = await open('/plan')
    await ready(app)

    const filled = [...app.root.querySelectorAll('button')].filter((b) => b.className.includes('bg-primary'))
    expect(filled.map((b) => b.hasAttribute('data-plan-suggest'))).toEqual([true])
    expect(findMealMenuButton(app.root)).not.toBeNull()
    expect(app.root.querySelector('button[aria-label="More for the plan"]')).not.toBeNull()
  })

  it('goes to the previous and the next week, and back to this week, with the week in the address', async () => {
    const app = await open('/plan')
    await ready(app)
    expect(app.root.querySelector('[data-plan-this-week]')).toBeNull()

    app.root.querySelector<HTMLButtonElement>('[data-plan-next]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-21'))
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-week]')!.getAttribute('data-week')).toBe('2026-12-21'))
    expect(findPostedRequests(app, 'GET', week('2026-12-21')).length).toBe(1)
    expect(app.root.querySelector('[data-plan-this-week]')).not.toBeNull()

    app.root.querySelector<HTMLButtonElement>('[data-plan-prev]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
    app.root.querySelector<HTMLButtonElement>('[data-plan-prev]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-07'))
    app.root.querySelector<HTMLButtonElement>('[data-plan-this-week]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-plan-week-title]')))
    expect(app.root.querySelector('[data-plan-this-week]')).toBeNull()
  })

  it('moves an address that is not a Monday to the week of that date, and one that is not a date to this week', async () => {
    const app = await open('/plan/2026-12-16')
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
    await app.router.push('/plan/soon')
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
  })

  it('shows a meal with its title linked to the recipe, its scale, who is eating and its note', async () => {
    current = makeWeekPlan([
      makeMeal('m1', tuesday, 0, { scale: makeFraction(2), eaterIds: [robin.id], everyone: false, note: 'Less spice', totalMinutes: 40, photo }),
      makeMeal('m2', tuesday, 1, { kind: 'EatingOut', recipeId: null, title: null }),
    ])
    const app = await open('/plan')
    await vi.waitFor(() => expect(day(app, tuesday).querySelectorAll('[data-planned-meal]')).toHaveLength(2))

    const [first, second] = [...day(app, tuesday).querySelectorAll('[data-planned-meal]')]
    expect(first!.querySelector('a[data-planned-title]')!.getAttribute('href')).toBe(`/recipes/${soupId}`)
    expect(readText(first!.querySelector('[data-planned-scale]'))).toBe('2×')
    expect(readText(first!.querySelector('[data-planned-eaters]'))).toBe('Eating: Robin')
    expect(readText(first!.querySelector('[data-planned-note]'))).toBe('Less spice')
    expect(readText(first!.querySelector('[data-planned-time]'))).toBe('40 min')
    expect(first!.querySelector('[data-planned-photo]')).not.toBeNull()
    expect(first!.getAttribute('data-kind')).toBe('Recipe')
    expect(readText(second!.querySelector('[data-planned-title]'))).toBe('Eating out')
    expect(second!.getAttribute('data-kind')).toBe('EatingOut')
    expect(second!.querySelector('a')).toBeNull()
    expect(second!.querySelector('[data-planned-scale]')).toBeNull()
    expect(second!.querySelector('[data-planned-eaters]')).toBeNull()
    expect(second!.querySelector('[data-planned-time]')).toBeNull()
    expect(second!.querySelector('[data-planned-photo]')).toBeNull()
    expect(second!.querySelector('[data-planned-photo-empty]')).toBeNull()
  })

  it('shows an empty tile for a recipe without a photo, and an Add button on an empty day', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0)])
    const app = await open('/plan')
    await ready(app)

    await vi.waitFor(() => expect(mealIn(app, tuesday).querySelector('[data-planned-photo-empty]')).not.toBeNull())
    expect(mealIn(app, tuesday).querySelector('[data-planned-photo]')).toBeNull()
    expect(day(app, friday).querySelectorAll('[data-planned-meal]')).toHaveLength(0)
    const add = day(app, friday).querySelector('[data-plan-add]')!
    expect(add.textContent!.trim()).toBe('Add')
    expect(add.getAttribute('aria-label')).toBe('Add a meal on Friday 18 December')
  })

  it('offers Cook as a link to cook mode in the meal menu', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0)])
    const app = await open('/plan')
    await ready(app)

    const entries = await readMenuEntries(findMealMenuButton(mealIn(app, tuesday)))

    expect(entries.map((entry) => entry.textContent!.trim())).toEqual(['Cook', 'Plan leftovers', 'Edit', 'Move', 'Remove'])
    expect(entries[0]!.getAttribute('href')).toBe(`/recipes/${soupId}/cook?scale=1&week=2026-12-14&meal=m1`)
  })

  it('adds a recipe chosen from the search to a day', async () => {
    let sent: unknown = null
    const app = await open('/plan', {
      [`POST ${week(monday)}/meals`]: async (request) => {
        sent = await request.json()
        current = makeWeekPlan([makeMeal('m1', tuesday, 0)])
        return Response.json(current)
      },
    })
    await ready(app)

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelectorAll('[data-plan-add-result]')).toHaveLength(2))
    ;[...findDialog()!.querySelectorAll<HTMLButtonElement>('[data-plan-add-result]')].find((b) => b.textContent?.includes('Lentil'))!.click()

    await vi.waitFor(() => expect(findAllTitles(day(app, tuesday))).toEqual(['Lentil soup']))
    expect(sent).toEqual({ day: tuesday, kind: 'Recipe', recipeId: soupId })
    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })

  it('adds eating out to a day', async () => {
    let sent: unknown = null
    const app = await open('/plan', {
      [`POST ${week(monday)}/meals`]: async (request) => {
        sent = await request.json()
        current = makeWeekPlan([makeMeal('m1', wednesday, 0, { kind: 'EatingOut', recipeId: null, title: null })])
        return Response.json(current)
      },
    })
    await ready(app)

    day(app, wednesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-add-eating-out]')).not.toBeNull())
    findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-eating-out]')!.click()

    await vi.waitFor(() => expect(findAllTitles(day(app, wednesday))).toEqual(['Eating out']))
    expect(sent).toEqual({ day: wednesday, kind: 'EatingOut' })
    expect(day(app, wednesday).querySelector('a[data-planned-title]')).toBeNull()
  })

  it('says what the server refused in the open dialog and keeps the day as it was', async () => {
    const app = await open('/plan', {
      [`POST ${week(monday)}/meals`]: () =>
        Response.json(
          { type: 'urn:kungfood:problem:plan-day-full', title: 'The day is full', status: 409, detail: 'A day holds at most 12 meals.' },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })
    await ready(app)

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-add-eating-out]')).not.toBeNull())
    findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-eating-out]')!.click()

    await expectToast('A day holds at most 12 meals.')
    expect(day(app, tuesday).querySelectorAll('[data-planned-meal]')).toHaveLength(0)
  })

  it('changes the scale, the eaters and the note of a meal', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0)])
    let sent: unknown = null
    const app = await open('/plan', {
      [`PUT ${week(monday)}/meals/m1`]: async (request) => {
        sent = await request.json()
        current = makeWeekPlan([makeMeal('m1', tuesday, 0, { scale: makeFraction(3, 2), eaterIds: [robin.id], everyone: false, note: 'Mild' })])
        return Response.json(current)
      },
    })
    await ready(app)

    await chooseFromMealMenu(mealIn(app, tuesday), 'Edit')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-edit-form]')).not.toBeNull())
    app.type(findDialog()!.querySelector<HTMLInputElement>('input[name="scale"]')!, '3/2')
    app.type(findDialog()!.querySelector<HTMLInputElement>('input[name="note"]')!, 'Mild')
    findDialog()!.querySelector<HTMLElement>('[data-plan-edit-eater] [role="checkbox"]')!.click()
    await vi.waitFor(() => expect(inDialog('Save').disabled).toBe(false))
    inDialog('Save').click()

    await vi.waitFor(() => expect(readText(day(app, tuesday).querySelector('[data-planned-scale]'))).toBe('1½×'))
    expect(sent).toEqual({ scale: makeFraction(3, 2), eaterIds: [robin.id], note: 'Mild' })
    expect(readText(day(app, tuesday).querySelector('[data-planned-eaters]'))).toBe('Eating: Robin')
  })

  it('refuses a scale that is not a whole number or a fraction before asking the server', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0)])
    const app = await open('/plan')
    await ready(app)

    await chooseFromMealMenu(mealIn(app, tuesday), 'Edit')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-edit-form]')).not.toBeNull())
    app.type(findDialog()!.querySelector<HTMLInputElement>('input[name="scale"]')!, '0')
    inDialog('Save').click()

    await vi.waitFor(() => expect(findDialog()!.textContent).toContain('Enter the scale as a whole number or a fraction'))
    expect(findPostedRequests(app, 'PUT', `${week(monday)}/meals/m1`)).toHaveLength(0)
  })

  it('moves a meal to another day by choosing the day and the place with the keyboard controls', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0), makeMeal('m2', friday, 0, { title: 'Soda bread', recipeId: breadId })])
    let sent: unknown = null
    const app = await open('/plan', {
      [`PUT ${week(monday)}/meals/m1/place`]: async (request) => {
        sent = await request.json()
        current = makeWeekPlan([makeMeal('m2', friday, 0, { title: 'Soda bread', recipeId: breadId }), makeMeal('m1', friday, 1)])
        return Response.json(current)
      },
    })
    await ready(app)

    await chooseFromMealMenu(mealIn(app, tuesday), 'Move')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-move-form]')).not.toBeNull())
    const select = findDialog()!.querySelector<HTMLSelectElement>('[data-plan-move-day] select')!
    select.value = friday
    select.dispatchEvent(new Event('change', { bubbles: true }))
    await vi.waitFor(() =>
      expect(findDialog()!.querySelector<HTMLSelectElement>('[data-plan-move-position] select')!.selectedOptions[0]!.textContent).toBe('After Soda bread'),
    )
    inDialog('Move').click()

    await vi.waitFor(() => expect(findAllTitles(day(app, tuesday))).toEqual([]))
    expect(findAllTitles(day(app, friday))).toEqual(['Soda bread', 'Lentil soup'])
    expect(sent).toEqual({ day: friday, position: 1 })
    await vi.waitFor(() => expect(document.activeElement).toBe(day(app, tuesday).querySelector('[data-plan-add]')))
  })

  it('reorders the meals of a day by choosing the first place', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0), makeMeal('m2', tuesday, 1, { title: 'Soda bread', recipeId: breadId })])
    let sent: unknown = null
    const app = await open('/plan', {
      [`PUT ${week(monday)}/meals/m2/place`]: async (request) => {
        sent = await request.json()
        current = makeWeekPlan([makeMeal('m2', tuesday, 0, { title: 'Soda bread', recipeId: breadId }), makeMeal('m1', tuesday, 1)])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(day(app, tuesday).querySelectorAll('[data-planned-meal]')).toHaveLength(2))

    await chooseFromMealMenu(mealIn(app, tuesday, 1), 'Move')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-move-form]')).not.toBeNull())
    const select = findDialog()!.querySelector<HTMLSelectElement>('[data-plan-move-position] select')!
    select.value = '0'
    select.dispatchEvent(new Event('change', { bubbles: true }))
    inDialog('Move').click()

    await vi.waitFor(() => expect(findAllTitles(day(app, tuesday))).toEqual(['Soda bread', 'Lentil soup']))
    expect(sent).toEqual({ day: tuesday, position: 0 })
  })

  it('removes a meal', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0)])
    const app = await open('/plan', {
      [`DELETE ${week(monday)}/meals/m1`]: () => {
        current = makeWeekPlan([])
        return Response.json(current)
      },
    })
    await ready(app)

    await chooseFromMealMenu(mealIn(app, tuesday), 'Remove')

    await vi.waitFor(() => expect(day(app, tuesday).querySelectorAll('[data-planned-meal]')).toHaveLength(0))
  })

  it('says a meal whose recipe was deleted and offers only Remove', async () => {
    current = makeWeekPlan([makeMeal('m1', tuesday, 0, { recipeGone: true })])
    const app = await open('/plan')
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-gone]')).not.toBeNull())

    const row = mealIn(app, tuesday)
    expect(readText(row.querySelector('[data-planned-title]'))).toBe('Lentil soup')
    expect(row.querySelector('a')).toBeNull()
    expect(row.querySelector('[data-planned-photo]')).toBeNull()
    expect(row.querySelector('[data-planned-photo-empty]')).toBeNull()
    const entries = await readMenuEntries(findMealMenuButton(row))
    expect(entries.map((entry) => entry.textContent!.trim())).toEqual(['Remove'])
  })

  it('says a connection is needed and asks the server for nothing while offline', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open('/plan')

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-offline]')).not.toBeNull())
    expect(readText(app.root.querySelector('[data-plan-offline]'))).toBe('The week plan needs a connection.')
    expect(findPostedRequests(app, 'GET', week(monday))).toHaveLength(0)
    expect(app.root.querySelector('[data-plan-day]')).toBeNull()
  })

  it('says it could not load the week and tries again', async () => {
    let fail = true
    const app = await open('/plan', {
      [`GET ${week(monday)}`]: () => (fail ? Response.json({ title: 'Broken', status: 500 }, { status: 500 }) : Response.json(current)),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-problem]')).not.toBeNull())

    fail = false
    app.button('Try again').click()

    await ready(app)
  })
})
