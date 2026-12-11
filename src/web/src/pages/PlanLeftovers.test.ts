import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail, WeekPlanDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, problem } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const week = `${base}/week-plans/2026-12-14`
const frac = (numerator: number, denominator = 1) => ({ numerator, denominator })
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const monday = '2026-12-14'
const tuesday = '2026-12-15'
const wednesday = '2026-12-16'
const thursday = '2026-12-17'
const friday = '2026-12-18'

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
const leftovers = (id: string, day: string, of: string, over: Partial<PlannedMealDetail> = {}) =>
  meal(id, day, 0, { kind: 'Leftovers', leftoversOf: of, sourceDay: tuesday, ...over })
const source = (leftoverIds: string[], over: Partial<PlannedMealDetail> = {}) => meal('m1', tuesday, 0, { leftoverIds, ...over })

let current: WeekPlanDetail
const plan = (meals: PlannedMealDetail[]): WeekPlanDetail => ({ week: monday, eaters: [sam], meals, addedToShoppingAt: null, householdAvoidsFoods: false })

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

const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const day = (app: App, date: string) => app.root.querySelector<HTMLElement>(`[data-plan-day][data-date="${date}"]`)!
const inDialog = (selector: string) => dialog()!.querySelector<HTMLElement>(selector)!
const choose = (select: HTMLSelectElement, value: string) => {
  select.value = value
  select.dispatchEvent(new Event('change', { bubbles: true }))
}
const optionValues = (selector: string) => [...inDialog(`${selector} select`).querySelectorAll('option')].map((option) => (option as HTMLOptionElement).value)
const posted = (app: App, method: string, path: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)

async function planLeftoversFrom(app: App) {
  await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-leftovers]')).not.toBeNull())
  day(app, tuesday).querySelector<HTMLButtonElement>('[data-planned-leftovers]')!.click()
  await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-leftovers-form]')).not.toBeNull())
}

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

describe('planning leftovers from a planned meal', () => {
  it('offers the meal own day and later days only, fills the new scale with twice the current one and sends it with the leftovers', async () => {
    current = plan([source([])])
    let sent: unknown = null
    const app = await open({
      [`POST ${week}/meals`]: async (request) => {
        sent = await request.json()
        current = plan([source(['l1'], { scale: frac(2) }), leftovers('l1', thursday, 'm1')])
        return Response.json(current)
      },
    })
    await planLeftoversFrom(app)

    expect(optionValues('[data-plan-leftovers-day]')).toEqual([tuesday, wednesday, thursday, friday, '2026-12-19', '2026-12-20'])
    expect((inDialog('input[name="scale"]') as HTMLInputElement).value).toBe('2')
    expect(text(inDialog('[data-plan-leftovers-now]'))).toBe('Lentil soup on Tuesday 15 December is at 1× now.')
    expect(text(inDialog('[data-plan-leftovers-says]'))).toBe('Lentil soup on Tuesday 15 December will be changed to 2×.')
    choose(inDialog('[data-plan-leftovers-day] select') as HTMLSelectElement, thursday)
    inDialog('[data-plan-leftovers-confirm]').click()

    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-meal]')).not.toBeNull())
    expect(sent).toEqual({ day: thursday, kind: 'Leftovers', leftoversOf: 'm1', sourceScale: frac(2) })
    expect(text(day(app, thursday).querySelector('[data-planned-title]'))).toBe('Leftovers of Lentil soup')
    expect(text(day(app, thursday).querySelector('[data-planned-leftovers-of]'))).toBe('Cooked on Tuesday 15 December')
    expect(text(day(app, tuesday).querySelector('[data-planned-scale]'))).toBe('2×')
    await vi.waitFor(() => expect(dialog()).toBeNull())
  })

  it('offers exactly twice a fractional scale: 3/2 gives 3', async () => {
    current = plan([source([], { scale: frac(3, 2) })])
    const app = await open()
    await planLeftoversFrom(app)
    expect((inDialog('input[name="scale"]') as HTMLInputElement).value).toBe('3')
    expect(text(inDialog('[data-plan-leftovers-now]'))).toContain('1½×')
  })

  it('sends no source scale when the member leaves the scale as it is, and says so', async () => {
    current = plan([source([])])
    let sent: unknown = null
    const app = await open({
      [`POST ${week}/meals`]: async (request) => {
        sent = await request.json()
        current = plan([source(['l1']), leftovers('l1', wednesday, 'm1')])
        return Response.json(current)
      },
    })
    await planLeftoversFrom(app)

    inDialog('[data-plan-leftovers-keep-scale] [role="checkbox"]').click()
    await vi.waitFor(() => expect(text(inDialog('[data-plan-leftovers-says]'))).toBe('Lentil soup on Tuesday 15 December stays at 1×.'))
    expect(dialog()!.querySelector('input[name="scale"]')).toBeNull()
    inDialog('[data-plan-leftovers-confirm]').click()

    await vi.waitFor(() => expect(sent).not.toBeNull())
    expect(sent).toEqual({ day: wednesday, kind: 'Leftovers', leftoversOf: 'm1' })
    await vi.waitFor(() => expect(text(day(app, tuesday).querySelector('[data-planned-scale]'))).toBeUndefined())
  })

  it('refuses a scale that is not a whole number or a fraction before asking the server', async () => {
    current = plan([source([])])
    const app = await open()
    await planLeftoversFrom(app)

    app.type(inDialog('input[name="scale"]') as HTMLInputElement, '1 1/2')
    inDialog('[data-plan-leftovers-confirm]').click()

    await vi.waitFor(() => expect(dialog()!.textContent).toContain('Enter the scale as a whole number or a fraction'))
    expect(posted(app, 'POST', `${week}/meals`)).toHaveLength(0)
  })

  it('says what the server refused in the dialog and leaves the week as it was', async () => {
    current = plan([source([])])
    const app = await open({
      [`POST ${week}/meals`]: () => problem(409, 'leftovers-before-source', 'Leftovers must come on a later day than the meal they are of.'),
    })
    await planLeftoversFrom(app)

    inDialog('[data-plan-leftovers-confirm]').click()

    await vi.waitFor(() => expect(text(inDialog('[data-plan-problem]'))).toContain('Leftovers must come on a later day'))
    expect(day(app, wednesday).querySelectorAll('[data-planned-meal]')).toHaveLength(0)
  })

  it('has no control on a leftovers meal, on eating out or on a meal whose recipe is gone', async () => {
    current = plan([
      source(['l1']),
      leftovers('l1', thursday, 'm1'),
      meal('m3', wednesday, 0, { kind: 'EatingOut', recipeId: null, title: null }),
      meal('m4', friday, 0, { recipeGone: true }),
    ])
    const app = await open()
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-meal]')).not.toBeNull())

    expect(day(app, tuesday).querySelector('[data-planned-leftovers]')).not.toBeNull()
    expect(day(app, thursday).querySelector('[data-planned-leftovers]')).toBeNull()
    expect(day(app, wednesday).querySelector('[data-planned-leftovers]')).toBeNull()
    expect(day(app, friday).querySelector('[data-planned-leftovers]')).toBeNull()
  })
})

describe('planning leftovers from Add a meal', () => {
  it('lists the earlier recipe meals, then asks the same scale question', async () => {
    current = plan([source([]), meal('m3', wednesday, 0, { kind: 'EatingOut', recipeId: null, title: null })])
    let sent: unknown = null
    const app = await open({
      [`POST ${week}/meals`]: async (request) => {
        sent = await request.json()
        current = plan([source(['l1'], { scale: frac(2) }), leftovers('l1', thursday, 'm1')])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-plan-add]')).not.toBeNull())

    day(app, thursday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-add-leftovers]')).not.toBeNull())
    inDialog('[data-plan-add-leftovers]').click()
    await vi.waitFor(() => expect(dialog()!.querySelectorAll('[data-plan-leftovers-source]')).toHaveLength(1))
    expect(text(inDialog('[data-plan-leftovers-source]'))).toBe('Lentil soup on Tuesday 15 December')
    expect(inDialog('[data-plan-leftovers-source]').getAttribute('data-meal-id')).toBe('m1')
    inDialog('[data-plan-leftovers-source]').click()

    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-leftovers-form]')).not.toBeNull())
    expect(dialog()!.querySelector('[data-plan-leftovers-day]')).toBeNull()
    expect((inDialog('input[name="scale"]') as HTMLInputElement).value).toBe('2')
    inDialog('[data-plan-leftovers-confirm]').click()

    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-meal]')).not.toBeNull())
    expect(sent).toEqual({ day: thursday, kind: 'Leftovers', leftoversOf: 'm1', sourceScale: frac(2) })
  })

  it('does not offer leftovers for a day before every recipe meal, or when only eating out or leftovers come earlier, and says why', async () => {
    current = plan([source(['l1']), leftovers('l1', thursday, 'm1'), meal('m3', monday, 0, { kind: 'EatingOut', recipeId: null, title: null })])
    const app = await open()
    await vi.waitFor(() => expect(day(app, monday).querySelector('[data-plan-add]')).not.toBeNull())

    day(app, monday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-add-eating-out]')).not.toBeNull())

    expect(dialog()!.querySelector('[data-plan-add-leftovers]')).toBeNull()
    expect(text(inDialog('[data-plan-leftovers-hint]'))).toBe('Leftovers can be planned for a meal earlier in the same week.')
  })

  it('offers a recipe meal planned on the same day', async () => {
    current = plan([source([])])
    const app = await open()
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-plan-add]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()

    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-add-leftovers]')).not.toBeNull())
  })
})

describe('a leftovers meal on the plan', () => {
  it('names its meal and the day it was cooked, links to the recipe and has no scale or Cook link', async () => {
    current = plan([source(['l1'], { scale: frac(2) }), leftovers('l1', thursday, 'm1', { note: 'Packed lunch' })])
    const app = await open()
    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-meal]')).not.toBeNull())

    const row = day(app, thursday).querySelector('[data-planned-meal]')!
    expect(row.getAttribute('data-kind')).toBe('Leftovers')
    expect(text(row.querySelector('a[data-planned-title]'))).toBe('Leftovers of Lentil soup')
    expect(row.querySelector('a[data-planned-title]')!.getAttribute('href')).toBe(`/recipes/${soupId}`)
    expect(text(row.querySelector('[data-planned-leftovers-of]'))).toBe('Cooked on Tuesday 15 December')
    expect(text(row.querySelector('[data-planned-note]'))).toBe('Packed lunch')
    expect(row.querySelector('[data-planned-scale]')).toBeNull()
    expect(row.querySelector('[data-planned-cook]')).toBeNull()
    expect(row.querySelector('[data-planned-leftovers]')).toBeNull()
    expect(row.querySelector('[data-planned-edit]')).not.toBeNull()
    expect(row.querySelector('[data-planned-move]')).not.toBeNull()
    expect(row.querySelector('[data-planned-remove]')).not.toBeNull()
  })

  it('edits who is eating and the note, without a scale field', async () => {
    current = plan([source(['l1']), leftovers('l1', thursday, 'm1')])
    let sent: unknown = null
    const app = await open({
      [`PUT ${week}/meals/l1`]: async (request) => {
        sent = await request.json()
        current = plan([source(['l1']), leftovers('l1', thursday, 'm1', { note: 'Cold' })])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-edit]')).not.toBeNull())

    day(app, thursday).querySelector<HTMLButtonElement>('[data-planned-edit]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-edit-form]')).not.toBeNull())
    expect(dialog()!.querySelector('input[name="scale"]')).toBeNull()
    app.type(inDialog('input[name="note"]') as HTMLInputElement, 'Cold')
    ;(inDialog('[data-plan-edit-save]') as HTMLButtonElement).click()

    await vi.waitFor(() => expect(text(day(app, thursday).querySelector('[data-planned-note]'))).toBe('Cold'))
    expect(sent).toEqual({ scale: frac(1), eaterIds: [sam.id], note: 'Cold' })
  })

  it('says the recipe is gone for both meals and offers only Remove on the leftovers', async () => {
    current = plan([source(['l1'], { recipeGone: true }), leftovers('l1', thursday, 'm1', { recipeGone: true })])
    const app = await open()
    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-gone]')).not.toBeNull())

    const row = day(app, thursday).querySelector('[data-planned-meal]')!
    expect(text(row.querySelector('[data-planned-title]'))).toBe('Leftovers of Lentil soup')
    expect(row.querySelector('a')).toBeNull()
    expect(row.querySelector('[data-planned-edit]')).toBeNull()
    expect(row.querySelector('[data-planned-move]')).toBeNull()
    expect(row.querySelector('[data-planned-remove]')).not.toBeNull()
    expect(day(app, tuesday).querySelector('[data-planned-gone]')).not.toBeNull()
  })
})

describe('moving a meal with leftovers', () => {
  it('offers leftovers only the source day and later, and only places after the source on its day', async () => {
    current = plan([source(['l1']), meal('m2', tuesday, 1, { title: 'Soda bread' }), leftovers('l1', thursday, 'm1')])
    const app = await open()
    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-move]')).not.toBeNull())

    day(app, thursday).querySelector<HTMLButtonElement>('[data-planned-move]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-move-form]')).not.toBeNull())

    expect(optionValues('[data-plan-move-day]')).toEqual([tuesday, wednesday, thursday, friday, '2026-12-19', '2026-12-20'])
    choose(inDialog('[data-plan-move-day] select') as HTMLSelectElement, tuesday)
    await vi.waitFor(() => expect(optionValues('[data-plan-move-position]')).toEqual(['1', '2']))
    expect(text(inDialog('[data-plan-move-position] select option'))).toBe('After Lentil soup')
  })

  it('offers the source only days up to its first leftovers and places before them', async () => {
    current = plan([source(['l1']), leftovers('l1', thursday, 'm1'), meal('m2', thursday, 1, { title: 'Soda bread' })])
    const app = await open()
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-move]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-planned-move]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-move-form]')).not.toBeNull())

    expect(optionValues('[data-plan-move-day]')).toEqual([monday, tuesday, wednesday, thursday])
    choose(inDialog('[data-plan-move-day] select') as HTMLSelectElement, thursday)
    await vi.waitFor(() => expect(optionValues('[data-plan-move-position]')).toEqual(['0']))
  })

  it('shows the server refusal in the dialog and keeps the plan as it was', async () => {
    current = plan([source(['l1']), leftovers('l1', thursday, 'm1')])
    const app = await open({
      [`PUT ${week}/meals/l1/place`]: () =>
        problem(409, 'leftovers-before-source', 'Leftovers must come on a later day than the meal they are of, or later on the same day.'),
    })
    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-move]')).not.toBeNull())

    day(app, thursday).querySelector<HTMLButtonElement>('[data-planned-move]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-move-form]')).not.toBeNull())
    ;(inDialog('[data-plan-move-confirm]') as HTMLButtonElement).click()

    await vi.waitFor(() => expect(text(inDialog('[data-plan-problem]'))).toContain('Leftovers must come on a later day'))
    expect(day(app, thursday).querySelectorAll('[data-planned-meal]')).toHaveLength(1)
  })
})

describe('removing a meal with leftovers', () => {
  it('asks first, says how many leftovers go with it and removes nothing until confirmed', async () => {
    current = plan([source(['l1', 'l2']), leftovers('l1', thursday, 'm1'), leftovers('l2', friday, 'm1')])
    const app = await open({
      [`DELETE ${week}/meals/m1`]: () => {
        current = plan([])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-remove]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-planned-remove]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-remove-confirm]')).not.toBeNull())

    expect(text(inDialog('[data-plan-remove-confirm]'))).toBe('Its 2 leftovers go with it: Thursday 17 December, Friday 18 December.')
    expect(posted(app, 'DELETE', `${week}/meals/m1`)).toHaveLength(0)
    inDialog('[data-plan-remove-confirm-yes]').click()

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-planned-meal]')).toHaveLength(0))
    expect(posted(app, 'DELETE', `${week}/meals/m1`)).toHaveLength(1)
  })

  it('keeps everything when the member backs out', async () => {
    current = plan([source(['l1']), leftovers('l1', thursday, 'm1')])
    const app = await open()
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-remove]')).not.toBeNull())

    day(app, tuesday).querySelector<HTMLButtonElement>('[data-planned-remove]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-remove-confirm]')).not.toBeNull())
    expect(text(inDialog('[data-plan-remove-confirm]'))).toContain('Its 1 leftover goes with it')
    ;[...dialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes('Keep it'))!.click()

    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(posted(app, 'DELETE', `${week}/meals/m1`)).toHaveLength(0)
    expect(app.root.querySelectorAll('[data-planned-meal]')).toHaveLength(2)
  })

  it('removes leftovers at once, without a question', async () => {
    current = plan([source(['l1']), leftovers('l1', thursday, 'm1')])
    const app = await open({
      [`DELETE ${week}/meals/l1`]: () => {
        current = plan([source([])])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(day(app, thursday).querySelector('[data-planned-remove]')).not.toBeNull())

    day(app, thursday).querySelector<HTMLButtonElement>('[data-planned-remove]')!.click()

    await vi.waitFor(() => expect(day(app, thursday).querySelectorAll('[data-planned-meal]')).toHaveLength(0))
    expect(document.body.querySelector('[data-plan-remove-confirm]')).toBeNull()
  })
})

describe('the shopping dialog', () => {
  it('lists the recipe meal only, not its leftovers', async () => {
    current = plan([source(['l1'], { scale: frac(2) }), leftovers('l1', thursday, 'm1')])
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector<HTMLButtonElement>('[data-plan-shop]')!.disabled).toBe(false))

    app.root.querySelector<HTMLButtonElement>('[data-plan-shop]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-shop-dialog]')).not.toBeNull())

    const rows = [...dialog()!.querySelectorAll('[data-plan-shop-meal]')]
    expect(rows.map((row) => row.getAttribute('data-meal-id'))).toEqual(['m1'])
    expect(text(rows[0])).toContain('2×')
  })
})

describe('offline', () => {
  it('switches the new controls off', async () => {
    current = plan([source(['l1']), leftovers('l1', thursday, 'm1')])
    const app = await open()
    await vi.waitFor(() => expect(day(app, tuesday).querySelector('[data-planned-leftovers]')).not.toBeNull())

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(day(app, tuesday).querySelector<HTMLButtonElement>('[data-planned-leftovers]')!.disabled).toBe(true))
    expect(day(app, tuesday).querySelector<HTMLButtonElement>('[data-planned-remove]')!.disabled).toBe(true)
  })
})
