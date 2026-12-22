import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail, PlannedOutcomeDetail, WeekPlanDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { makeFraction, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const week = (monday: string) => `${base}/week-plans/${monday}`
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam', hasLogin: true, dietaryFlags: [] as string[] }
const robin = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Robin', hasLogin: false, dietaryFlags: [] as string[] }
const alex = { id: 'aaaaaaaa-0000-4000-8000-000000000003', name: 'Alex', hasLogin: false, dietaryFlags: [] as string[] }

const monday = '2026-12-14'
const lastMonday = '2026-12-07'
const yesterday = '2026-12-15'
const today = '2026-12-16'
const tomorrow = '2026-12-17'

const none: PlannedOutcomeDetail = { kind: 'None' }

const makeMeal = (id: string, day: string, over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id,
  day,
  position: 0,
  kind: 'Recipe',
  recipeGone: false,
  scale: makeFraction(2),
  eaterIds: [sam.id, robin.id],
  everyone: false,
  foodConflicts: [],
  outcome: none,
  recipeId: soupId,
  title: 'Lentil soup',
  ...over,
})

const makeWeekPlan = (meals: PlannedMealDetail[], date = monday): WeekPlanDetail => ({
  week: date,
  eaters: [
    { id: sam.id, name: 'Sam' },
    { id: robin.id, name: 'Robin' },
    { id: alex.id, name: 'Alex' },
  ],
  meals,
  addedToShoppingAt: null,
})

let current: WeekPlanDetail
let last: WeekPlanDetail

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
async function open(path = '/plan', extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  return mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/recipes`]: () => Response.json([{ id: soupId, title: 'Lentil soup', createdAt: '2026-12-01T10:00:00Z', tags: [] }]),
      [`GET ${base}/eaters`]: () => Response.json([sam, robin, alex]),
      [`GET ${week(monday)}`]: () => Response.json(current),
      [`GET ${week(lastMonday)}`]: () => Response.json(last),
      [`GET ${week('2026-12-21')}`]: () => Response.json(makeWeekPlan([], '2026-12-21')),
      ...extra,
    },
    true,
  )
}

const row = (app: Awaited<ReturnType<typeof open>>, id: string) => app.root.querySelector<HTMLElement>(`[data-planned-meal][data-meal-id="${id}"]`)!
const form = () => document.body.querySelector<HTMLElement>('[data-cook-log-form]')
const findSentRequests = (app: Awaited<ReturnType<typeof open>>, method: string, path: string) =>
  app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  current = makeWeekPlan([])
  last = makeWeekPlan([], lastMonday)
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('which meals ask how it went', () => {
  it('asks for a recipe meal of yesterday and of today, not of tomorrow, eating out, leftovers or a deleted recipe', async () => {
    current = makeWeekPlan([
      makeMeal('past', yesterday),
      makeMeal('now', today),
      makeMeal('later', tomorrow),
      makeMeal('out', yesterday, { kind: 'EatingOut', recipeId: null, title: null, position: 1 }),
      makeMeal('left', yesterday, { kind: 'Leftovers', leftoversOf: 'past', position: 2 }),
      makeMeal('gone', yesterday, { recipeGone: true, position: 3 }),
    ])
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-planned-meal]')).toHaveLength(6))

    const asking = [...app.root.querySelectorAll('[data-planned-meal]')].filter((r) => r.querySelector('[data-planned-ask]')).map((r) => r.getAttribute('data-meal-id'))
    expect(asking.sort()).toEqual(['now', 'past'])
    expect(readText(row(app, 'past').querySelector('[data-planned-ask]'))).toContain('How did it go?')
    expect(readText(row(app, 'past').querySelector('[data-planned-record]'))).toBe('Record it')
    expect(readText(row(app, 'past').querySelector('[data-planned-skip]'))).toBe('Did not cook it')
  })

  it('does not ask for a meal that is cooked or skipped', async () => {
    current = makeWeekPlan([
      makeMeal('cooked', yesterday, { outcome: { kind: 'Cooked', entryId: 'e1', cookedOn: yesterday, verdicts: [] } }),
      makeMeal('skipped', yesterday, { outcome: { kind: 'Skipped' }, position: 1 }),
    ])
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-planned-meal]')).toHaveLength(2))

    expect(app.root.querySelector('[data-planned-ask]')).toBeNull()
  })
})

describe('recording it', () => {
  it('opens the cook form with the meal day and scale and a row for each planned eater', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday)])
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'm1')).not.toBeNull())

    row(app, 'm1').querySelector<HTMLButtonElement>('[data-planned-record]')!.click()
    await vi.waitFor(() => expect(form()!.querySelectorAll('[data-verdict-eater]')).toHaveLength(2))

    expect(form()!.querySelector<HTMLInputElement>('input[name="cooked-on"]')!.value).toBe(yesterday)
    expect(form()!.querySelector<HTMLInputElement>('input[name="cook-scale"]')!.value).toBe('2')
    expect([...form()!.querySelectorAll('[data-verdict-eater]')].map((r) => r.getAttribute('data-verdict-eater'))).toEqual([sam.id, robin.id])
    expect([...form()!.querySelectorAll('[data-verdict-add] option')].map((o) => o.textContent)).toEqual(['Choose who', 'Alex'])
  })

  it('adds a row for an eater who was not planned', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday)])
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'm1')).not.toBeNull())
    row(app, 'm1').querySelector<HTMLButtonElement>('[data-planned-record]')!.click()
    await vi.waitFor(() => expect(form()!.querySelector('[data-verdict-add] select')).not.toBeNull())

    const select = form()!.querySelector<HTMLSelectElement>('[data-verdict-add] select')!
    select.value = alex.id
    select.dispatchEvent(new Event('change', { bubbles: true }))

    await vi.waitFor(() => expect(form()!.querySelector(`[data-verdict-eater="${alex.id}"]`)).not.toBeNull())
    expect(form()!.querySelector('[data-verdict-add]')).toBeNull()
  })

  it('saves with the planned meal named and then shows the meal cooked with each verdict, without a reload', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday)])
    let body: unknown = null
    const app = await open('/plan', {
      [`POST ${base}/recipes/${soupId}/cook-log`]: async (request) => {
        body = await request.json()
        current = makeWeekPlan([
          makeMeal('m1', yesterday, {
            outcome: {
              kind: 'Cooked',
              entryId: 'e1',
              cookedOn: yesterday,
              verdicts: [
                { eaterId: robin.id, eaterName: 'Robin', verdict: 'Refused' },
                { eaterId: sam.id, eaterName: 'Sam', verdict: 'Loved' },
              ],
            },
          }),
        ])
        return Response.json({ id: 'e1' }, { status: 201 })
      },
    })
    await vi.waitFor(() => expect(row(app, 'm1')).not.toBeNull())
    row(app, 'm1').querySelector<HTMLButtonElement>('[data-planned-record]')!.click()
    await vi.waitFor(() => expect(form()!.querySelectorAll('[data-verdict-eater]')).toHaveLength(2))
    for (const [id, verdict] of [[sam.id, 'Loved'], [robin.id, 'Refused']] as const) {
      const select = form()!.querySelector<HTMLSelectElement>(`[data-verdict-eater="${id}"] select`)!
      select.value = verdict
      select.dispatchEvent(new Event('change', { bubbles: true }))
    }

    form()!.querySelector<HTMLButtonElement>('[data-cook-log-save]')!.click()

    await vi.waitFor(() => expect(row(app, 'm1').querySelector('[data-planned-cooked]')).not.toBeNull())
    expect(body).toMatchObject({
      cookedOn: yesterday,
      scale: { numerator: 2, denominator: 1 },
      plannedMeal: { week: monday, mealId: 'm1' },
      verdicts: [
        { eaterId: sam.id, verdict: 'Loved' },
        { eaterId: robin.id, verdict: 'Refused' },
      ],
    })
    const verdicts = [...row(app, 'm1').querySelectorAll('[data-planned-verdict]')]
    expect(verdicts.map((v) => [v.getAttribute('data-eater-id'), v.getAttribute('data-verdict'), readText(v)])).toEqual([
      [robin.id, 'Refused', 'Robin: Refused'],
      [sam.id, 'Loved', 'Sam: Loved'],
    ])
    expect(row(app, 'm1').querySelector('[data-planned-ask]')).toBeNull()
    expect(readText(row(app, 'm1').querySelector('[data-planned-cooked]'))).toMatch(/^Cooked/)
  })

  it('says on the row when the entry is dated on another day than the meal', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday, { outcome: { kind: 'Cooked', entryId: 'e1', cookedOn: today, verdicts: [] } })])
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'm1').querySelector('[data-planned-cooked]')).not.toBeNull())

    expect(readText(row(app, 'm1').querySelector('[data-planned-cooked]'))).toBe('Cooked on Wednesday 16 December')
  })

  it('shows a refusal in the form and keeps the meal asking', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday)])
    const app = await open('/plan', {
      [`POST ${base}/recipes/${soupId}/cook-log`]: () =>
        Response.json({ type: 'urn:kungfood:problem:planned-meal-already-recorded', title: 'Recorded', status: 409, detail: 'The planned meal already has a cook log entry.' }, { status: 409 }),
    })
    await vi.waitFor(() => expect(row(app, 'm1')).not.toBeNull())
    row(app, 'm1').querySelector<HTMLButtonElement>('[data-planned-record]')!.click()
    await vi.waitFor(() => expect(form()).not.toBeNull())

    form()!.querySelector<HTMLButtonElement>('[data-cook-log-save]')!.click()

    await expectToast('already has a cook log entry')
    expect(row(app, 'm1').querySelector('[data-planned-ask]')).not.toBeNull()
  })
})

describe('did not cook it', () => {
  it('skips with the device date, shows Not cooked and no question, and asks again after Undo', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday)])
    const bodies: unknown[] = []
    const app = await open('/plan', {
      [`PUT ${week(monday)}/meals/m1/skipped`]: async (request) => {
        const body = (await request.json()) as { skipped: boolean }
        bodies.push(body)
        current = makeWeekPlan([makeMeal('m1', yesterday, { outcome: body.skipped ? { kind: 'Skipped' } : none })])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(row(app, 'm1').querySelector('[data-planned-skip]')).not.toBeNull())

    row(app, 'm1').querySelector<HTMLButtonElement>('[data-planned-skip]')!.click()
    await vi.waitFor(() => expect(row(app, 'm1').querySelector('[data-planned-skipped]')).not.toBeNull())

    expect(readText(row(app, 'm1').querySelector('[data-planned-skipped]'))).toContain('Not cooked')
    expect(row(app, 'm1').querySelector('[data-planned-ask]')).toBeNull()

    row(app, 'm1').querySelector<HTMLButtonElement>('[data-planned-unskip]')!.click()
    await vi.waitFor(() => expect(row(app, 'm1').querySelector('[data-planned-ask]')).not.toBeNull())
    expect(bodies).toEqual([
      { skipped: true, today },
      { skipped: false, today },
    ])
    expect(row(app, 'm1').querySelector('[data-planned-skipped]')).toBeNull()
  })
})

describe('the waiting banner', () => {
  it('counts the meals waiting this week and last week and links to last week', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday), makeMeal('later', tomorrow, { position: 1 })])
    last = makeWeekPlan([makeMeal('l1', '2026-12-08')], lastMonday)
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-waiting]')?.getAttribute('data-count')).toBe('2'))

    const banner = app.root.querySelector('[data-plan-waiting]')!
    expect(readText(banner)).toContain('2 meals are waiting for an answer: 1 this week, 1 last week.')
    const link = banner.querySelector('[data-plan-waiting-last-week]')!
    expect(link.getAttribute('href')).toBe(`/plan/${lastMonday}`)

    ;(link as HTMLElement).click()
    await vi.waitFor(() => expect(app.where().path).toBe(`/plan/${lastMonday}`))
    await vi.waitFor(() => expect(row(app, 'l1').querySelector('[data-planned-ask]')).not.toBeNull())
    expect(app.root.querySelector('[data-plan-waiting]')).toBeNull()
  })

  it('has no link when last week has nothing waiting, and counts a single meal in the singular', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday)])
    last = makeWeekPlan([makeMeal('l1', '2026-12-08', { outcome: { kind: 'Skipped' } }), makeMeal('l2', '2026-12-09', { kind: 'EatingOut', recipeId: null, title: null, position: 1 })], lastMonday)
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-waiting]')).not.toBeNull())

    expect(readText(app.root.querySelector('[data-plan-waiting]'))).toBe('1 meal is waiting for an answer.')
    expect(app.root.querySelector('[data-plan-waiting-last-week]')).toBeNull()
  })

  it('names only last week when this week has nothing waiting', async () => {
    current = makeWeekPlan([makeMeal('later', tomorrow)])
    last = makeWeekPlan([makeMeal('l1', '2026-12-08')], lastMonday)
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-waiting-last-week]')).not.toBeNull())

    expect(readText(app.root.querySelector('[data-plan-waiting]'))).toContain('1 meal is waiting for an answer from last week.')
  })

  it('is not there when nothing waits, and falls away when the last meal is answered', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday)])
    const app = await open('/plan', {
      [`PUT ${week(monday)}/meals/m1/skipped`]: () => {
        current = makeWeekPlan([makeMeal('m1', yesterday, { outcome: { kind: 'Skipped' } })])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-waiting]')).not.toBeNull())

    row(app, 'm1').querySelector<HTMLButtonElement>('[data-planned-skip]')!.click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-waiting]')).toBeNull())
  })

  it('is only on the current week', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday)])
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-waiting]')).not.toBeNull())

    app.root.querySelector<HTMLButtonElement>('[data-plan-next]')!.click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-week]')!.getAttribute('data-week')).toBe('2026-12-21'))
    expect(app.root.querySelector('[data-plan-waiting]')).toBeNull()
  })

  it('counts this week alone when last week could not be read', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday)])
    const app = await open('/plan', { [`GET ${week(lastMonday)}`]: () => Response.json({ title: 'Broken', status: 500 }, { status: 500 }) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-waiting]')).not.toBeNull())

    expect(readText(app.root.querySelector('[data-plan-waiting]'))).toBe('1 meal is waiting for an answer.')
  })
})

describe('offline', () => {
  it('switches Record it, Did not cook it and Undo off', async () => {
    current = makeWeekPlan([makeMeal('m1', yesterday), makeMeal('m2', yesterday, { outcome: { kind: 'Skipped' }, position: 1 })])
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'm1').querySelector('[data-planned-record]')).not.toBeNull())

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(row(app, 'm1').querySelector<HTMLButtonElement>('[data-planned-record]')!.disabled).toBe(true))
    expect(row(app, 'm1').querySelector<HTMLButtonElement>('[data-planned-skip]')!.disabled).toBe(true)
    expect(row(app, 'm2').querySelector<HTMLButtonElement>('[data-planned-unskip]')!.disabled).toBe(true)
    expect(findSentRequests(app, 'PUT', `${week(monday)}/meals/m1/skipped`)).toHaveLength(0)
  })
})
