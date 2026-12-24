import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail, RecipeFoodConflictDetail, WeekPlanDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soupId } from '@/test/recipeFakes'
import { openMealPanel } from '@/test/planFakes'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const week = `${base}/week-plans/2026-12-14`
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const robin = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Robin' }
const longName = 'Bartholomew-Alexander Montgomery-Featherstonehaugh'
const tuesday = '2026-12-15'

const makeConflict = (eater: { id: string; name: string }, food: string, kind: 'Allergy' | 'Avoids'): RecipeFoodConflictDetail => ({
  eaterId: eater.id,
  eaterName: eater.name,
  food: food.toLowerCase(),
  foodName: food,
  kind,
  lineIds: ['line-1'],
})

const makeMeal = (over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id: 'm1',
  day: tuesday,
  position: 0,
  kind: 'Recipe',
  recipeGone: false,
  shopped: false,
  scale: { numerator: 1, denominator: 1 },
  eaterIds: [sam.id, robin.id],
  everyone: true,
  foodConflicts: [],
  outcome: { kind: 'None' },
  recipeId: soupId,
  title: 'Weeknight Dal',
  ...over,
})

let current: WeekPlanDetail
const makeWeekPlan = (meals: PlannedMealDetail[], eaters = [sam, robin]): WeekPlanDetail => ({
  week: '2026-12-14',
  eaters,
  meals,
  addedToShoppingAt: null,
})

async function open(extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) {
  stubViewport(390)
  stubContainerWidth(390)
  return mountRoutedApp(
    '/plan',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/recipes`]: () => Response.json([]),
      [`GET ${week}`]: () => Response.json(current),
      [`GET ${base}/week-plans/2026-12-21`]: () => Response.json({ ...makeWeekPlan([]), week: '2026-12-21' }),
      [`GET ${base}/week-plans/2026-12-07`]: () => Response.json({ ...makeWeekPlan([]), week: '2026-12-07' }),
      ...extra,
    },
    true,
  )
}

const row = (app: Awaited<ReturnType<typeof open>>, id = 'm1') => app.root.querySelector<HTMLElement>(`[data-planned-meal][data-meal-id="${id}"]`)!
const findAllNotices = (element: Element) => [...element.querySelectorAll('[data-planned-conflict]')]

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

const findShortWarnings = (element: Element) => [...element.querySelectorAll('[data-meal-warning]')]

async function openPanelOf(app: Awaited<ReturnType<typeof open>>, id = 'm1') {
  await vi.waitFor(() => expect(row(app, id)).not.toBeNull())
  await openMealPanel(row(app, id))
  return findDialog()!
}

describe('food warnings on the plan', () => {
  it('names each person’s foods on the meal, allergies first and said as such', async () => {
    current = makeWeekPlan([makeMeal({ foodConflicts: [makeConflict(robin, 'Mushroom', 'Avoids'), makeConflict(sam, 'Peanut', 'Allergy')] })])
    const app = await open()
    await vi.waitFor(() => expect(row(app)).not.toBeNull())

    expect(findShortWarnings(row(app)).map(readText)).toEqual(['Allergy. Sam: peanut', 'Robin: mushroom'])
    expect(app.root.querySelector('[role="alert"]')).toBeNull()
  })

  it('lists the warnings in full in the meal’s panel, grouped and worded as on the recipe page', async () => {
    current = makeWeekPlan([
      makeMeal({ foodConflicts: [makeConflict(sam, 'Peanut', 'Allergy'), makeConflict(robin, 'Peanut', 'Allergy'), makeConflict(robin, 'Mushroom', 'Avoids')] }),
    ])
    const app = await open()
    const panel = await openPanelOf(app)

    const list = panel.querySelector('[data-planned-conflicts]')!
    expect(list.tagName).toBe('UL')
    expect(list.getAttribute('aria-label')).toBe('Foods someone does not eat in Weeknight Dal')
    expect(findAllNotices(panel).map(readText)).toEqual(['Contains peanut: Robin and Sam are allergic.', 'Contains mushroom: Robin does not eat it.'])
    expect(findAllNotices(panel).map((n) => [n.getAttribute('data-kind'), n.getAttribute('data-food')])).toEqual([
      ['Allergy', 'peanut'],
      ['Avoids', 'mushroom'],
    ])
  })

  it('marks an allergy by an icon and weight as well as colour, and an avoided food without them', async () => {
    current = makeWeekPlan([makeMeal({ foodConflicts: [makeConflict(sam, 'Peanut', 'Allergy'), makeConflict(robin, 'Mushroom', 'Avoids')] })])
    const app = await open()
    const panel = await openPanelOf(app)

    const [allergy, avoids] = findAllNotices(panel)
    expect(allergy!.className).toContain('font-semibold')
    expect(avoids!.className).not.toContain('font-semibold')
    expect(allergy!.querySelector('svg, [data-icon], span.iconify, i')?.outerHTML).not.toBe(avoids!.querySelector('svg, [data-icon], span.iconify, i')?.outerHTML)
  })

  it('shows none on a meal without warnings', async () => {
    current = makeWeekPlan([makeMeal(), makeMeal({ id: 'm2', kind: 'EatingOut', recipeId: undefined, title: undefined })])
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'm2')).not.toBeNull())

    expect(app.root.querySelector('[data-meal-warning]')).toBeNull()
  })

  it('wraps a long eater name', async () => {
    const long = { id: 'aaaaaaaa-0000-4000-8000-000000000003', name: longName }
    current = makeWeekPlan([makeMeal({ eaterIds: [long.id], everyone: false, foodConflicts: [makeConflict(long, 'Peanut', 'Allergy')] })], [sam, long])
    const app = await open()
    const panel = await openPanelOf(app)

    expect(readText(findAllNotices(panel)[0])).toBe(`Contains peanut: ${longName} is allergic.`)
    expect(findAllNotices(panel)[0]!.querySelector('span.break-words')).not.toBeNull()
    expect(findShortWarnings(row(app))[0]!.className).toContain('break-words')
  })

  it('shows the leftovers’ own warnings', async () => {
    current = makeWeekPlan([
      makeMeal(),
      makeMeal({ id: 'm2', day: '2026-12-17', kind: 'Leftovers', leftoversOf: 'm1', eaterIds: [robin.id], everyone: false, foodConflicts: [makeConflict(robin, 'Mushroom', 'Avoids')] }),
    ])
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'm2')).not.toBeNull())

    expect(findShortWarnings(row(app, 'm2'))).toHaveLength(1)
    expect(findShortWarnings(row(app, 'm1'))).toHaveLength(0)
  })
})
