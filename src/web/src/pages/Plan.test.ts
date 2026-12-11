import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail, WeekPlanDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const week = (monday: string) => `${base}/week-plans/${monday}`
const frac = (numerator: number, denominator = 1) => ({ numerator, denominator })
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const robin = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Robin' }
const breadId = '55555555-0000-4000-8000-000000000001'

const recipeItem = (id: string, title: string) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] })

const meal = (id: string, day: string, position: number, over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id,
  day,
  position,
  kind: 'Recipe',
  recipeGone: false,
  scale: frac(1),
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
const plan = (meals: PlannedMealDetail[], date = monday, addedToShoppingAt: string | null = null): WeekPlanDetail => ({
  week: date,
  eaters: [sam, robin],
  meals,
  addedToShoppingAt,
  householdAvoidsFoods: false,
})

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const answers = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: () => Response.json([recipeItem(soupId, 'Lentil soup'), recipeItem(breadId, 'Soda bread')]),
  [`GET ${week(monday)}`]: () => Response.json(current),
  [`GET ${week('2026-12-21')}`]: () => Response.json(plan([], '2026-12-21')),
  [`GET ${week('2026-12-07')}`]: () => Response.json(plan([], '2026-12-07')),
  ...extra,
})

async function open(path: string, extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  return mountRoutedApp(path, answers(extra), true)
}

const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const inDialog = (label: string) => [...dialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes(label)) as HTMLButtonElement
const day = (app: Awaited<ReturnType<typeof open>>, date: string) => app.root.querySelector<HTMLElement>(`[data-plan-day][data-date="${date}"]`)!
const titles = (element: Element) => [...element.querySelectorAll('[data-planned-title]')].map(text)
const posted = (app: Awaited<ReturnType<typeof open>>, method: string, path: string) =>
  app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  current = plan([])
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
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-empty]')).not.toBeNull())

    expect(app.root.querySelector('[data-plan-week]')!.getAttribute('data-week')).toBe(monday)
    const days = [...app.root.querySelectorAll('[data-plan-day]')]
    expect(days.map((d) => d.getAttribute('data-date'))).toEqual([
      '2026-12-14', '2026-12-15', '2026-12-16', '2026-12-17', '2026-12-18', '2026-12-19', '2026-12-20',
    ])
    expect(days.filter((d) => d.hasAttribute('data-today')).map((d) => d.getAttribute('data-date'))).toEqual([wednesday])
    expect(text(app.root.querySelector('[data-plan-week-title]'))).toBe('14 to 20 December 2026')
  })

  it('goes to the previous and the next week, and back to this week, with the week in the address', async () => {
    const app = await open('/plan')
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-empty]')).not.toBeNull())
    expect(app.root.querySelector<HTMLButtonElement>('[data-plan-this-week]')!.disabled).toBe(true)

    app.root.querySelector<HTMLButtonElement>('[data-plan-next]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-21'))
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-week]')!.getAttribute('data-week')).toBe('2026-12-21'))
    expect(posted(app, 'GET', week('2026-12-21')).length).toBe(1)
    expect(app.root.querySelector<HTMLButtonElement>('[data-plan-this-week]')!.disabled).toBe(false)

    app.root.querySelector<HTMLButtonElement>('[data-plan-prev]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
    app.root.querySelector<HTMLButtonElement>('[data-plan-prev]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-07'))
    app.root.querySelector<HTMLButtonElement>('[data-plan-this-week]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
  })

  it('moves an address that is not a Monday to the week of that date, and one that is not a date to this week', async () => {
    const app = await open('/plan/2026-12-16')
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
    await app.router.push('/plan/soon')
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
  })

  it('shows a meal with its title linked to the recipe, its scale, who is eating and its note', async () => {
    current = plan([
      meal('m1', tuesday, 0, { scale: frac(2), eaterIds: [robin.id], everyone: false, note: 'Less spice' }),
      meal('m2', tuesday, 1, { kind: 'EatingOut', recipeId: null, title: null }),
    ])
    const app = await open('/plan')
    await vi.waitFor(() => expect(day(app, tuesday).querySelectorAll('[data-planned-meal]')).toHaveLength(2))

    const [first, second] = [...day(app, tuesday).querySelectorAll('[data-planned-meal]')]
    expect(first!.querySelector('a[data-planned-title]')!.getAttribute('href')).toBe(`/recipes/${soupId}`)
    expect(text(first!.querySelector('[data-planned-scale]'))).toBe('2×')
    expect(text(first!.querySelector('[data-planned-eaters]'))).toBe('Eating: Robin')
    expect(text(first!.querySelector('[data-planned-note]'))).toBe('Less spice')
    expect(first!.querySelector('[data-planned-cook]')!.getAttribute('href')).toBe(`/recipes/${soupId}/cook`)
    expect(first!.getAttribute('data-kind')).toBe('Recipe')
    expect(text(second!.querySelector('[data-planned-title]'))).toBe('Eating out')
    expect(second!.getAttribute('data-kind')).toBe('EatingOut')
    expect(second!.querySelector('a')).toBeNull()
    expect(second!.querySelector('[data-planned-scale]')).toBeNull()
    expect(second!.querySelector('[data-planned-eaters]')).toBeNull()
  })

  it('adds a recipe chosen from the search to a day', async () => {
    let sent: unknown = null
    const app = await open('/plan', {
      [`POST ${week(monday)}/meals`]: async (request) => {
        sent = await request.json()
        current = plan([meal('m1', tuesday, 0)])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-empty]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelectorAll('[data-plan-add-result]')).toHaveLength(2))
    ;[...dialog()!.querySelectorAll<HTMLButtonElement>('[data-plan-add-result]')].find((b) => b.textContent?.includes('Lentil'))!.click()

    await vi.waitFor(() => expect(titles(day(app, tuesday))).toEqual(['Lentil soup']))
    expect(sent).toEqual({ day: tuesday, kind: 'Recipe', recipeId: soupId })
    await vi.waitFor(() => expect(dialog()).toBeNull())
  })

  it('adds eating out to a day', async () => {
    let sent: unknown = null
    const app = await open('/plan', {
      [`POST ${week(monday)}/meals`]: async (request) => {
        sent = await request.json()
        current = plan([meal('m1', wednesday, 0, { kind: 'EatingOut', recipeId: null, title: null })])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-empty]')).not.toBeNull())

    day(app, wednesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-add-eating-out]')).not.toBeNull())
    dialog()!.querySelector<HTMLButtonElement>('[data-plan-add-eating-out]')!.click()

    await vi.waitFor(() => expect(titles(day(app, wednesday))).toEqual(['Eating out']))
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
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-empty]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-add-eating-out]')).not.toBeNull())
    dialog()!.querySelector<HTMLButtonElement>('[data-plan-add-eating-out]')!.click()

    await vi.waitFor(() => expect(text(dialog()!.querySelector('[data-plan-problem]'))).toContain('A day holds at most 12 meals.'))
    expect(day(app, tuesday).querySelectorAll('[data-planned-meal]')).toHaveLength(0)
  })

  it('changes the scale, the eaters and the note of a meal', async () => {
    current = plan([meal('m1', tuesday, 0)])
    let sent: unknown = null
    const app = await open('/plan', {
      [`PUT ${week(monday)}/meals/m1`]: async (request) => {
        sent = await request.json()
        current = plan([meal('m1', tuesday, 0, { scale: frac(3, 2), eaterIds: [robin.id], everyone: false, note: 'Mild' })])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-edit]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-planned-edit]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-edit-form]')).not.toBeNull())
    app.type(dialog()!.querySelector<HTMLInputElement>('input[name="scale"]')!, '3/2')
    app.type(dialog()!.querySelector<HTMLInputElement>('input[name="note"]')!, 'Mild')
    dialog()!.querySelector<HTMLElement>('[data-plan-edit-eater] [role="checkbox"]')!.click()
    await vi.waitFor(() => expect(inDialog('Save').disabled).toBe(false))
    inDialog('Save').click()

    await vi.waitFor(() => expect(text(day(app, tuesday).querySelector('[data-planned-scale]'))).toBe('1½×'))
    expect(sent).toEqual({ scale: frac(3, 2), eaterIds: [robin.id], note: 'Mild' })
    expect(text(day(app, tuesday).querySelector('[data-planned-eaters]'))).toBe('Eating: Robin')
  })

  it('refuses a scale that is not a whole number or a fraction before asking the server', async () => {
    current = plan([meal('m1', tuesday, 0)])
    const app = await open('/plan')
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-edit]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-planned-edit]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-edit-form]')).not.toBeNull())
    app.type(dialog()!.querySelector<HTMLInputElement>('input[name="scale"]')!, '0')
    inDialog('Save').click()

    await vi.waitFor(() => expect(dialog()!.textContent).toContain('Enter the scale as a whole number or a fraction'))
    expect(posted(app, 'PUT', `${week(monday)}/meals/m1`)).toHaveLength(0)
  })

  it('moves a meal to another day by choosing the day and the place with the keyboard controls', async () => {
    current = plan([meal('m1', tuesday, 0), meal('m2', friday, 0, { title: 'Soda bread', recipeId: breadId })])
    let sent: unknown = null
    const app = await open('/plan', {
      [`PUT ${week(monday)}/meals/m1/place`]: async (request) => {
        sent = await request.json()
        current = plan([meal('m2', friday, 0, { title: 'Soda bread', recipeId: breadId }), meal('m1', friday, 1)])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-move]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-planned-move]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-move-form]')).not.toBeNull())
    const select = dialog()!.querySelector<HTMLSelectElement>('[data-plan-move-day] select')!
    select.value = friday
    select.dispatchEvent(new Event('change', { bubbles: true }))
    await vi.waitFor(() =>
      expect(dialog()!.querySelector<HTMLSelectElement>('[data-plan-move-position] select')!.selectedOptions[0]!.textContent).toBe('After Soda bread'),
    )
    inDialog('Move').click()

    await vi.waitFor(() => expect(titles(day(app, tuesday))).toEqual([]))
    expect(titles(day(app, friday))).toEqual(['Soda bread', 'Lentil soup'])
    expect(sent).toEqual({ day: friday, position: 1 })
    await vi.waitFor(() => expect(document.activeElement).toBe(day(app, tuesday).querySelector('[data-plan-add]')))
  })

  it('reorders the meals of a day by choosing the first place', async () => {
    current = plan([meal('m1', tuesday, 0), meal('m2', tuesday, 1, { title: 'Soda bread', recipeId: breadId })])
    let sent: unknown = null
    const app = await open('/plan', {
      [`PUT ${week(monday)}/meals/m2/place`]: async (request) => {
        sent = await request.json()
        current = plan([meal('m2', tuesday, 0, { title: 'Soda bread', recipeId: breadId }), meal('m1', tuesday, 1)])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(day(app, tuesday).querySelectorAll('[data-planned-meal]')).toHaveLength(2))

    day(app, tuesday).querySelectorAll<HTMLButtonElement>('[data-planned-move]')[1]!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-move-form]')).not.toBeNull())
    const select = dialog()!.querySelector<HTMLSelectElement>('[data-plan-move-position] select')!
    select.value = '0'
    select.dispatchEvent(new Event('change', { bubbles: true }))
    inDialog('Move').click()

    await vi.waitFor(() => expect(titles(day(app, tuesday))).toEqual(['Soda bread', 'Lentil soup']))
    expect(sent).toEqual({ day: tuesday, position: 0 })
  })

  it('removes a meal', async () => {
    current = plan([meal('m1', tuesday, 0)])
    const app = await open('/plan', {
      [`DELETE ${week(monday)}/meals/m1`]: () => {
        current = plan([])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-remove]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-planned-remove]')!.click()

    await vi.waitFor(() => expect(day(app, tuesday).querySelectorAll('[data-planned-meal]')).toHaveLength(0))
  })

  it('says a meal whose recipe was deleted and offers only Remove', async () => {
    current = plan([meal('m1', tuesday, 0, { recipeGone: true })])
    const app = await open('/plan')
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-gone]')).not.toBeNull())

    const row = day(app, tuesday).querySelector('[data-planned-meal]')!
    expect(text(row.querySelector('[data-planned-title]'))).toBe('Lentil soup')
    expect(row.querySelector('a')).toBeNull()
    expect(row.querySelector('[data-planned-edit]')).toBeNull()
    expect(row.querySelector('[data-planned-move]')).toBeNull()
    expect(row.querySelector('[data-planned-cook]')).toBeNull()
    expect(row.querySelector('[data-planned-remove]')).not.toBeNull()
  })

  it('says a connection is needed and asks the server for nothing while offline', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open('/plan')

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-offline]')).not.toBeNull())
    expect(text(app.root.querySelector('[data-plan-offline]'))).toBe('The week plan needs a connection.')
    expect(posted(app, 'GET', week(monday))).toHaveLength(0)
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

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-empty]')).not.toBeNull())
  })
})
