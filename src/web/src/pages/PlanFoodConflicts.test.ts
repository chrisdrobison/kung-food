import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail, RecipeFoodConflictDetail, WeekPlanDetail } from '@/api'
import { conflictsLimit } from '@/features/household/foodLimits'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMealMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const week = `${base}/week-plans/2026-12-14`
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const robin = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Robin' }
const longName = 'Bartholomew-Alexander Montgomery-Featherstonehaugh'
const tuesday = '2026-12-15'

const conflict = (eater: { id: string; name: string }, food: string, kind: 'Allergy' | 'Avoids'): RecipeFoodConflictDetail => ({
  eaterId: eater.id,
  eaterName: eater.name,
  food: food.toLowerCase(),
  foodName: food,
  kind,
  lineIds: ['line-1'],
})

const meal = (over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id: 'm1',
  day: tuesday,
  position: 0,
  kind: 'Recipe',
  recipeGone: false,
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
const plan = (meals: PlannedMealDetail[], householdAvoidsFoods = true, eaters = [sam, robin]): WeekPlanDetail => ({
  week: '2026-12-14',
  eaters,
  meals,
  addedToShoppingAt: null,
  householdAvoidsFoods,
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
      [`GET ${base}/week-plans/2026-12-21`]: () => Response.json({ ...plan([]), week: '2026-12-21' }),
      [`GET ${base}/week-plans/2026-12-07`]: () => Response.json({ ...plan([]), week: '2026-12-07' }),
      ...extra,
    },
    true,
  )
}

const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const row = (app: Awaited<ReturnType<typeof open>>, id = 'm1') => app.root.querySelector<HTMLElement>(`[data-planned-meal][data-meal-id="${id}"]`)!
const notices = (element: Element) => [...element.querySelectorAll('[data-planned-conflict]')]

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

describe('food warnings on the plan', () => {
  it('lists a meal\'s warnings under its title, allergies first, grouped and worded as on the recipe page', async () => {
    current = plan([
      meal({
        foodConflicts: [
          conflict(sam, 'Peanut', 'Allergy'),
          conflict(robin, 'Peanut', 'Allergy'),
          conflict(robin, 'Mushroom', 'Avoids'),
        ],
      }),
    ])
    const app = await open()
    await vi.waitFor(() => expect(row(app).querySelector('[data-planned-conflicts]')).not.toBeNull())

    const list = row(app).querySelector('[data-planned-conflicts]')!
    expect(list.tagName).toBe('UL')
    expect(list.getAttribute('aria-label')).toBe('Foods someone does not eat in Weeknight Dal')
    expect(notices(row(app)).map(text)).toEqual(['Contains peanut: Robin and Sam are allergic.', 'Contains mushroom: Robin does not eat it.'])
    expect(notices(row(app)).map((n) => [n.getAttribute('data-kind'), n.getAttribute('data-food')])).toEqual([
      ['Allergy', 'peanut'],
      ['Avoids', 'mushroom'],
    ])
    expect(app.root.querySelector('[role="alert"]')).toBeNull()
    const title = row(app).querySelector('[data-planned-title]')!
    expect(title.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('marks an allergy by an icon and weight as well as colour, and an avoided food without them', async () => {
    current = plan([meal({ foodConflicts: [conflict(sam, 'Peanut', 'Allergy'), conflict(robin, 'Mushroom', 'Avoids')] })])
    const app = await open()
    await vi.waitFor(() => expect(notices(row(app))).toHaveLength(2))

    const [allergy, avoids] = notices(row(app))
    expect(allergy!.className).toContain('font-semibold')
    expect(avoids!.className).not.toContain('font-semibold')
    expect(allergy!.querySelector('svg, [data-icon], span.iconify, i')?.outerHTML).not.toBe(avoids!.querySelector('svg, [data-icon], span.iconify, i')?.outerHTML)
  })

  it('shows no list on a meal without warnings and no limits text when nobody keeps a food', async () => {
    current = plan([meal(), meal({ id: 'm2', kind: 'EatingOut', recipeId: undefined, title: undefined })], false)
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'm2')).not.toBeNull())

    expect(app.root.querySelector('[data-planned-conflicts]')).toBeNull()
    expect(app.root.querySelector('[data-plan-conflicts-limit]')).toBeNull()
  })

  it('says what the warnings cannot promise once, even when no meal warns', async () => {
    current = plan([
      meal({ foodConflicts: [conflict(sam, 'Peanut', 'Allergy')] }),
      meal({ id: 'm2', position: 1, foodConflicts: [conflict(robin, 'Mushroom', 'Avoids')] }),
      meal({ id: 'm3', position: 2 }),
    ])
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-conflicts-limit]')).not.toBeNull())

    expect(app.root.querySelectorAll('[data-plan-conflicts-limit]')).toHaveLength(1)
    expect(text(app.root.querySelector('[data-plan-conflicts-limit]'))).toBe(conflictsLimit)
  })

  it('wraps a long eater name inside the row', async () => {
    const long = { id: 'aaaaaaaa-0000-4000-8000-000000000003', name: longName }
    current = plan([meal({ eaterIds: [long.id], everyone: false, foodConflicts: [conflict(long, 'Peanut', 'Allergy')] })], true, [sam, long])
    const app = await open()
    await vi.waitFor(() => expect(notices(row(app))).toHaveLength(1))

    expect(text(notices(row(app))[0])).toBe(`Contains peanut: ${longName} is allergic.`)
    expect(notices(row(app))[0]!.querySelector('span.break-words')).not.toBeNull()
  })

  it('shows the leftovers\' own warnings', async () => {
    current = plan([
      meal(),
      meal({ id: 'm2', day: '2026-12-17', kind: 'Leftovers', leftoversOf: 'm1', eaterIds: [robin.id], everyone: false, foodConflicts: [conflict(robin, 'Mushroom', 'Avoids')] }),
    ])
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'm2').querySelector('[data-planned-conflicts]')).not.toBeNull())

    expect(row(app, 'm2').querySelector('[data-planned-conflicts]')!.getAttribute('aria-label')).toBe('Foods someone does not eat in Leftovers of Weeknight Dal')
    expect(row(app, 'm1').querySelector('[data-planned-conflicts]')).toBeNull()
  })

  it('takes the warnings from the answer to an edit, so unticking an eater removes theirs', async () => {
    current = plan([meal({ foodConflicts: [conflict(sam, 'Peanut', 'Allergy'), conflict(robin, 'Mushroom', 'Avoids')] })])
    const app = await open({
      [`PUT ${week}/meals/m1`]: () => {
        current = plan([meal({ eaterIds: [robin.id], everyone: false, foodConflicts: [conflict(robin, 'Mushroom', 'Avoids')] })])
        return Response.json(current)
      },
    })
    await vi.waitFor(() => expect(notices(row(app))).toHaveLength(2))

    await chooseFromMealMenu(row(app), 'Edit')
    await vi.waitFor(() => expect(document.body.querySelector('[data-plan-edit-form]')).not.toBeNull())
    document.body.querySelector<HTMLElement>('[data-plan-edit-eater] [role="checkbox"]')!.click()
    const save = () => [...document.body.querySelectorAll<HTMLButtonElement>('[role="dialog"] button')].find((b) => b.textContent?.includes('Save'))!
    await vi.waitFor(() => expect(save().disabled).toBe(false))
    save().click()

    await vi.waitFor(() => expect(notices(row(app)).map(text)).toEqual(['Contains mushroom: Robin does not eat it.']))
  })
})
