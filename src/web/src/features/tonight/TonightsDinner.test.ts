import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { NewCookLogEntry, NewPlannedMeal, PlannedMealDetail, ProposedRecipeDetail, RecipeDetail, WeekPlanDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { setVisibility } from '@/test/pageVisibility'
import { findDialog, findRequests, readText } from '@/test/queries'
import { household, householdId, makeFraction, soup, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const weekPath = (monday: string) => `${base}/week-plans/${monday}`
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const robin = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Robin' }
const lastMonday = '2026-12-07'
const monday = '2026-12-14'
const nextMonday = '2026-12-21'
const yesterday = '2026-12-17'
const today = '2026-12-18'
const chiliId = '66666666-0000-4000-8000-000000000001'
const pieId = '66666666-0000-4000-8000-000000000002'
const mealId = (at: number) => `99999999-0000-4000-8000-00000000000${at}`

const chili: RecipeDetail = { ...soup, id: chiliId, title: 'Black bean chili', totalMinutes: 70 }
const pie: RecipeDetail = { ...soup, id: pieId, title: 'Pie', stepGroups: [] }
const recipes = [{ ...soup, totalMinutes: 40 }, chili, pie]

const makeMeal = (id: string, day: string, over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id,
  day,
  position: 0,
  kind: 'Recipe',
  recipeGone: false,
  shopped: false,
  scale: makeFraction(1),
  eaterIds: [sam.id, robin.id],
  everyone: true,
  foodConflicts: [],
  outcome: { kind: 'None' },
  recipeId: soupId,
  title: 'Lentil soup',
  totalMinutes: 40,
  ...over,
})

let weeks: Record<string, PlannedMealDetail[]>
let nextId: number

const answerWeek = (monday: string): WeekPlanDetail => ({ week: monday, eaters: [sam, robin], meals: weeks[monday] ?? [], addedToShoppingAt: null })
const readMonday = (request: Request) => new URL(request.url).pathname.split('/week-plans/')[1]!.split('/')[0]!
const readMealId = (request: Request) => new URL(request.url).pathname.split('/meals/')[1]!.split('/')[0]!

/** Renumbers each day's places from 0, in the order held. */
function renumber(meals: PlannedMealDetail[]) {
  const counts = new Map<string, number>()
  return meals.map((meal) => {
    const position = counts.get(meal.day) ?? 0
    counts.set(meal.day, position + 1)
    return { ...meal, position }
  })
}

async function addPlanned(request: Request) {
  const monday = readMonday(request)
  const body = (await request.json()) as NewPlannedMeal
  const recipe = recipes.find((r) => r.id === body.recipeId)
  const made = makeMeal(mealId(nextId++), body.day, {
    kind: body.kind,
    recipeId: body.recipeId,
    title: recipe?.title ?? body.title,
    totalMinutes: null,
    scale: body.scale ?? makeFraction(1),
    note: body.note,
  })
  weeks[monday] = renumber([...(weeks[monday] ?? []), made])
  return Response.json(answerWeek(monday))
}

function removePlanned(request: Request) {
  const monday = readMonday(request)
  weeks[monday] = renumber((weeks[monday] ?? []).filter((meal) => meal.id !== readMealId(request)))
  return Response.json(answerWeek(monday))
}

async function placePlanned(request: Request) {
  const monday = readMonday(request)
  const { position } = (await request.json()) as { day: string; position: number }
  const moved = weeks[monday]!.find((meal) => meal.id === readMealId(request))!
  const others = weeks[monday]!.filter((meal) => meal !== moved)
  const before = others.filter((meal) => meal.day === moved.day)[position]
  others.splice(before ? others.indexOf(before) : others.length, 0, moved)
  weeks[monday] = renumber(others)
  return Response.json(answerWeek(monday))
}

async function skipPlanned(request: Request) {
  const monday = readMonday(request)
  const { skipped } = (await request.json()) as { skipped: boolean }
  weeks[monday] = weeks[monday]!.map((meal) => (meal.id === readMealId(request) ? { ...meal, outcome: { kind: skipped ? ('Skipped' as const) : ('None' as const) } } : meal))
  return Response.json(answerWeek(monday))
}

async function recordPlanned(request: Request) {
  const body = (await request.json()) as NewCookLogEntry
  const { week, mealId } = body.plannedMeal!
  weeks[week] = weeks[week]!.map((meal) => (meal.id === mealId ? { ...meal, outcome: { kind: 'Cooked' as const, entryId: 'e1', cookedOn: body.cookedOn, verdicts: [] } } : meal))
  return Response.json({ id: 'e1' })
}

type Answers = Record<string, (request: Request) => Response | Promise<Response>>

/** The API as a household with three recipes, planning what `weeks` holds. */
function buildAnswers(extra: Answers = {}): Answers {
  const answers: Answers = {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/households': () => Response.json([household]),
    [`GET ${base}/recipes`]: () => Response.json(recipes.map((r) => ({ id: r.id, title: r.title, createdAt: r.createdAt, tags: [] }))),
    [`GET ${base}/eaters`]: () => Response.json([sam, robin].map((eater) => ({ ...eater, hasLogin: true, dietaryFlags: [], foods: [] }))),
    [`GET ${base}/pantry`]: () => Response.json({ version: 1, locations: [{ id: 'l', name: 'Fridge', stock: [{ id: 's', name: 'Cilantro', state: 'Have', useBy: today }] }] }),
    [`GET ${base}/shopping-list`]: () =>
      Response.json({ version: 1, aisles: [{ aisle: 'Produce', items: [{ id: 'i', text: 'Limes', checked: false, amount: { parts: [], estimate: false }, contributions: [] }] }] }),
    [`POST ${weekPath(monday)}/meals`]: addPlanned,
    [`POST ${weekPath(nextMonday)}/meals`]: addPlanned,
  }
  for (const week of [lastMonday, monday, nextMonday]) answers[`GET ${weekPath(week)}`] = () => Response.json(answerWeek(week))
  for (const recipe of recipes) {
    answers[`GET ${base}/recipes/${recipe.id}`] = () => Response.json(recipe)
    answers[`GET ${base}/pantry/recipes/${recipe.id}`] = () =>
      Response.json({ stocked: true, missing: ['Lemongrass'], substituted: [], unrecognised: 0, useSoon: [], lines: [{ lineId: 'a', fit: 'OnHand' }, { lineId: 'b', fit: 'ToBuy' }] })
  }
  for (const meals of Object.values(weeks)) {
    for (const meal of meals) {
      const week = meal.day < monday ? lastMonday : meal.day < nextMonday ? monday : nextMonday
      answers[`DELETE ${weekPath(week)}/meals/${meal.id}`] = removePlanned
      answers[`PUT ${weekPath(week)}/meals/${meal.id}/skipped`] = skipPlanned
    }
  }
  for (let at = 1; at < 10; at++) {
    answers[`DELETE ${weekPath(monday)}/meals/${mealId(at)}`] = removePlanned
    answers[`PUT ${weekPath(monday)}/meals/${mealId(at)}/place`] = placePlanned
  }
  return { ...answers, ...extra }
}

async function open(extra: Answers = {}, width = 1360) {
  stubViewport(width)
  return mountRoutedApp('/', buildAnswers(extra), true)
}
type App = Awaited<ReturnType<typeof open>>

const find = (app: App, hook: string) => app.root.querySelector<HTMLElement>(`[data-${hook}]`)
const press = (app: App, hook: string) => find(app, hook)!.click()
const title = (app: App) => readText(app.root.querySelector('h1'))
const waitForTitle = (app: App, words: string) => vi.waitFor(() => expect(title(app)).toBe(words))
const pickInDialog = async (recipeId: string) => {
  await vi.waitFor(() => expect(findDialog()?.querySelector(`[data-recipe-id="${recipeId}"]`)).toBeTruthy())
  findDialog()!.querySelector<HTMLButtonElement>(`[data-recipe-id="${recipeId}"]`)!.click()
}

const swap = async (app: App, recipeId = chiliId, old = 'Lentil soup') => {
  press(app, 'tonight-swap')
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
  expect(readText(findDialog())).toContain(`Swap ${old}`)
  await pickInDialog(recipeId)
}

const pressUndo = async () => {
  await vi.waitFor(() => expect([...document.querySelectorAll('button')].some((b) => b.textContent?.trim() === 'Undo')).toBe(true))
  ;[...document.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Undo')!.click()
}
const readDay = () => (weeks[monday] ?? []).filter((meal) => meal.day === today).map((meal) => meal.title)

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] })
  vi.setSystemTime(new Date(2026, 11, 18, 10, 0))
  weeks = {}
  nextId = 5
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  setVisibility('visible')
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe("tonight's dinner", () => {
  it('is the heading, with its time, people and the pantry, and ways to cook it, see it and swap it', async () => {
    weeks[monday] = [makeMeal(mealId(1), today, { scale: makeFraction(2), note: 'Use the big pot' })]
    const app = await open()
    await waitForTitle(app, 'Lentil soup')

    const header = find(app, 'tonight-header')!
    expect(readText(header)).toContain('Tonight, Friday 18 December')
    expect(readText(header)).toContain('40 min')
    expect(readText(header)).toContain('2×')
    expect(readText(header)).toContain('Everyone is eating')
    expect(readText(header)).toContain('Use the big pot')
    await vi.waitFor(() => expect(readText(find(app, 'pantry-words'))).toBe('You have 1 of 2 ingredients. Still to buy: lemongrass.'))
    expect(find(app, 'tonight-start')!.getAttribute('href')).toBe(`/recipes/${soupId}/cook?scale=2&week=${monday}&meal=${mealId(1)}`)
    expect(find(app, 'tonight-see')!.getAttribute('href')).toBe(`/recipes/${soupId}`)
    expect(find(app, 'tonight-swap')).not.toBeNull()
    expect(app.root.querySelector('[aria-current="page"]')!.textContent).toContain('Tonight')
  })

  it('has no Start cooking for a recipe with no steps', async () => {
    weeks[monday] = [makeMeal(mealId(1), today, { recipeId: pieId, title: 'Pie' })]
    const app = await open()
    await waitForTitle(app, 'Pie')

    await vi.waitFor(() => expect(find(app, 'tonight-start')).toBeNull())
    expect(find(app, 'tonight-see')).not.toBeNull()
  })

  it.each([
    ['leftovers', { kind: 'Leftovers' as const, sourceDay: '2026-12-16' }, 'Leftovers of Lentil soup', 'Cooked on Wednesday', true],
    ['eating out', { kind: 'EatingOut' as const, recipeId: null, title: null, note: 'At Robin’s' }, 'Eating out', 'At Robin’s', false],
    ['a deleted recipe', { recipeGone: true }, 'Lentil soup', 'This recipe was deleted.', false],
    ['cooked', { outcome: { kind: 'Cooked' as const, entryId: 'e', cookedOn: today, verdicts: [] } }, 'Lentil soup', 'Cooked.', true],
    ['not cooked', { outcome: { kind: 'Skipped' as const } }, 'Lentil soup', 'Not cooked.', true],
  ])('says %s and offers no Start cooking', async (_, over, heading, words, seen) => {
    weeks[monday] = [makeMeal(mealId(1), today, over)]
    const app = await open()
    await waitForTitle(app, heading)

    expect(readText(find(app, 'tonight-header'))).toContain(words)
    expect(find(app, 'tonight-start')).toBeNull()
    expect(!!find(app, 'tonight-see')).toBe(seen)
    expect(!!find(app, 'tonight-swap')).toBe(!('outcome' in over && over.outcome.kind === 'Cooked'))
  })

  it('has the day’s other meals under it', async () => {
    weeks[monday] = renumber([
      makeMeal(mealId(1), today, { outcome: { kind: 'Cooked', entryId: 'e', cookedOn: today, verdicts: [] } }),
      makeMeal(mealId(2), today, { recipeId: chiliId, title: 'Black bean chili' }),
    ])
    const app = await open()
    await waitForTitle(app, 'Black bean chili')

    expect(readText(find(app, 'tonight-also'))).toContain('Also today')
    expect(readText(find(app, 'tonight-also'))).toContain('Lentil soup')
  })
})

describe('the next five days', () => {
  it('names a food someone does not eat, and adds a dinner to next week', async () => {
    weeks[monday] = [makeMeal(mealId(1), '2026-12-19', { foodConflicts: [{ eaterId: sam.id, eaterName: 'Sam', food: 'sesame', foodName: 'Sesame', kind: 'Allergy', lineIds: [] }] })]
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-next-day]')).toHaveLength(5))

    expect(readText(app.root.querySelector('[data-next-day][data-date="2026-12-19"]'))).toContain('Sam: sesame')

    app.root.querySelector<HTMLButtonElement>('[data-next-day][data-date="2026-12-21"] [data-next-add]')!.click()
    await pickInDialog(chiliId)

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-next-day][data-date="2026-12-21"]'))).toContain('Black bean chili'))
    expect(findRequests(app, 'POST', `${weekPath(nextMonday)}/meals`)).toHaveLength(1)
  })

  it('is only tomorrow on a phone', async () => {
    const app = await open({}, 390)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-next-day]')).toHaveLength(1))

    expect(readText(app.root.querySelector('[data-next-day]'))).toContain('Tomorrow')
  })
})

describe('nothing planned', () => {
  const suggestion = (recipeId: string, title: string, reasons: string[]): ProposedRecipeDetail => ({ recipeId, title, reasons })
  const proposal = () =>
    Response.json({
      days: [{ day: today, pick: suggestion(chiliId, 'Black bean chili', ['Never cooked']), alternates: [suggestion(soupId, 'Lentil soup', ['Sam loved it'])], eaters: [sam, robin], budgetMinutes: null, locked: false, scale: 1, leftovers: null }],
      leftOut: 0,
      preferences: [],
    })

  it('suggests a dish, the next on Another, and plans it', async () => {
    const app = await open({
      [`POST ${weekPath(monday)}/proposal`]: proposal,
      [`POST ${weekPath(monday)}/proposal/accepted`]: () => {
        weeks[monday] = [makeMeal(mealId(1), today)]
        return Response.json(answerWeek(monday))
      },
    })
    await waitForTitle(app, 'Nothing planned')
    await vi.waitFor(() => expect(readText(find(app, 'tonight-header'))).toContain('How about Black bean chili?'))
    await vi.waitFor(() => expect(readText(find(app, 'tonight-header'))).toContain('1 hr 10 min. Never cooked.'))
    expect(await findRequests(app, 'POST', `${weekPath(monday)}/proposal`)[0]!.json()).toEqual({ days: [today], today, without: [], nights: [], pantryFirst: 'some' })

    press(app, 'suggestion-another')
    await vi.waitFor(() => expect(readText(find(app, 'tonight-header'))).toContain('How about Lentil soup?'))
    press(app, 'suggestion-another')
    await vi.waitFor(() => expect(readText(find(app, 'tonight-header'))).toContain('How about Black bean chili?'))
    press(app, 'suggestion-another')
    await vi.waitFor(() => expect(readText(find(app, 'tonight-header'))).toContain('How about Lentil soup?'))
    press(app, 'suggestion-plan')

    await waitForTitle(app, 'Lentil soup')
    expect(await findRequests(app, 'POST', `${weekPath(monday)}/proposal/accepted`)[0]!.json()).toEqual({ picks: [{ day: today, recipeId: soupId }] })
  })

  it('offers to choose a dinner when there is no suggestion', async () => {
    const app = await open()
    await waitForTitle(app, 'Nothing planned')

    expect(find(app, 'suggestion-plan')).toBeNull()
    press(app, 'choose-dinner')
    await pickInDialog(chiliId)
    await waitForTitle(app, 'Black bean chili')
  })

  it('leads to the recipes when there are none', async () => {
    const app = await open({
      [`GET ${base}/recipes`]: () => Response.json([]),
      [`POST ${weekPath(monday)}/proposal`]: () => Response.json({ days: [{ day: today, pick: null, alternates: [], eaters: [], budgetMinutes: null, locked: false, scale: 1, leftovers: null }], leftOut: 0, preferences: [] }),
    })

    await vi.waitFor(() => expect(readText(find(app, 'tonight-header'))).toContain('There are no recipes to plan yet.'))
    expect(find(app, 'go-to-recipes')!.getAttribute('href')).toBe('/recipes')
    expect(find(app, 'choose-dinner')).toBeNull()
  })
})

describe('swapping', () => {
  it('puts the chosen dish in the old one’s place, and Undo puts the old one back with its scale and note', async () => {
    weeks[monday] = renumber([
      makeMeal(mealId(1), today, { scale: makeFraction(2), note: 'Big pot' }),
      makeMeal(mealId(2), today, { kind: 'EatingOut', recipeId: null, title: null }),
    ])
    const app = await open()
    await waitForTitle(app, 'Lentil soup')

    await swap(app)

    await waitForTitle(app, 'Black bean chili')
    await expectToast('Black bean chili is planned instead of Lentil soup.')
    expect(readDay()).toEqual(['Black bean chili', null])
    const added = await findRequests(app, 'POST', `${weekPath(monday)}/meals`)[0]!.json()
    expect(added).toMatchObject({ day: today, recipeId: chiliId, eaterIds: [sam.id, robin.id] })

    await pressUndo()

    await waitForTitle(app, 'Lentil soup')
    expect(readDay()).toEqual(['Lentil soup', null])
    expect(await findRequests(app, 'POST', `${weekPath(monday)}/meals`)[1]!.json()).toMatchObject({ recipeId: soupId, scale: makeFraction(2), note: 'Big pot', eaterIds: [sam.id, robin.id] })
  })

  it('says both are planned when the old one cannot be removed', async () => {
    weeks[monday] = [makeMeal(mealId(1), today)]
    const app = await open({ [`DELETE ${weekPath(monday)}/meals/${mealId(1)}`]: () => makeProblemResponse(500, 'broken', 'No.') })
    await waitForTitle(app, 'Lentil soup')

    await swap(app)

    await expectToast('Both Black bean chili and Lentil soup are planned.')
    await vi.waitFor(() => expect(readText(find(app, 'tonight-also'))).toContain('Black bean chili'))
  })

  it('says the old one is back without its answer when Undo cannot mark it as not cooked again', async () => {
    weeks[monday] = [makeMeal(mealId(1), today, { outcome: { kind: 'Skipped' } })]
    const refuse = () => makeProblemResponse(500, 'broken', 'No.')
    const app = await open(Object.fromEntries([2, 3, 4, 5, 6, 7, 8, 9].map((at) => [`PUT ${weekPath(monday)}/meals/${mealId(at)}/skipped`, refuse])))
    await waitForTitle(app, 'Lentil soup')
    await swap(app)
    await waitForTitle(app, 'Black bean chili')

    await pressUndo()

    await expectToast('Lentil soup is planned again, but not marked as not cooked.')
    expect(readDay()).toEqual(['Lentil soup'])
  })

  it('asks first when the dinner has leftovers, naming their days, and offers no Undo', async () => {
    weeks[monday] = [makeMeal(mealId(1), today, { leftoverIds: [mealId(2)] }), makeMeal(mealId(2), '2026-12-20', { kind: 'Leftovers', leftoversOf: mealId(1) })]
    const app = await open()
    await waitForTitle(app, 'Lentil soup')

    press(app, 'tonight-swap')
    await vi.waitFor(() => expect(readText(findDialog())).toContain('Its 1 leftover goes with it: Sunday 20 December.'))
    document.querySelector<HTMLButtonElement>('[data-swap-confirm-yes]')!.click()
    await vi.waitFor(() => expect(readText(findDialog())).toContain('Swap Lentil soup'))
    await pickInDialog(chiliId)

    await expectToast('Black bean chili is planned instead of Lentil soup.')
    expect([...document.querySelectorAll('button')].some((b) => b.textContent?.trim() === 'Undo')).toBe(false)
  })
})

describe('how was it', () => {
  const lastNight = () => {
    weeks[monday] = [makeMeal(mealId(1), yesterday, { scale: makeFraction(2) })]
  }
  const cookLog = () => ({ [`POST ${base}/recipes/${soupId}/cook-log`]: recordPlanned })

  it('saves a verdict on the planned day at the planned scale, and the question goes', async () => {
    lastNight()
    const app = await open(cookLog())
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-how-eater]')).toHaveLength(2))
    expect(readText(find(app, 'how'))).toContain('Lentil soup, Thursday 17 December')

    app.root.querySelector<HTMLButtonElement>('button[aria-label="Sam: Loved"]')!.click()
    press(app, 'how-add-note')
    await vi.waitFor(() => expect(app.root.querySelector('textarea[name="how-note"]')).not.toBeNull())
    app.type(app.root.querySelector<HTMLInputElement>('textarea[name="how-note"]')!, 'More chili')
    press(app, 'how-save')

    await vi.waitFor(() => expect(find(app, 'how')).toBeNull())
    expect(await findRequests(app, 'POST', `${base}/recipes/${soupId}/cook-log`)[0]!.json()).toEqual({
      cookedOn: yesterday,
      scale: makeFraction(2),
      note: 'More chili',
      verdicts: [{ eaterId: sam.id, verdict: 'Loved' }],
      plannedMeal: { week: monday, mealId: mealId(1) },
    })
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('h1')))
  })

  it('asks what is left in a panel when there is something to ask', async () => {
    lastNight()
    const app = await open({
      ...cookLog(),
      [`GET ${base}/pantry/recipes/${soupId}/use`]: () => Response.json({ rows: [{ stockId: 's', name: 'Cilantro', locationName: 'Fridge', before: { state: 'Have' }, after: { state: 'Low' }, estimate: false }] }),
    })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-how-eater]')).toHaveLength(2))

    press(app, 'how-save')

    await vi.waitFor(() => expect(readText(findDialog())).toContain('What is left?'))
  })

  it('does not cook it, and asks again after Undo', async () => {
    lastNight()
    const app = await open()
    await vi.waitFor(() => expect(find(app, 'how-skip')).not.toBeNull())

    press(app, 'how-skip')
    await vi.waitFor(() => expect(find(app, 'how')).toBeNull())
    await pressUndo()

    await vi.waitFor(() => expect(find(app, 'how')).not.toBeNull())
  })

  it('is a row on a phone that opens the form as a sheet with Did not cook it in place of Cancel', async () => {
    lastNight()
    const app = await open(cookLog(), 390)
    await vi.waitFor(() => expect(readText(find(app, 'how-row'))).toContain('How was it?'))
    expect(readText(find(app, 'how-row'))).toContain('Lentil soup, Thursday 17 December')

    press(app, 'how-row')
    await vi.waitFor(() => expect(findDialog()?.querySelectorAll('[data-verdict-eater]')).toHaveLength(2))
    expect(findDialog()!.querySelector('[data-cook-log-cancel]')).toBeNull()
    findDialog()!.querySelector<HTMLButtonElement>('[data-cook-log-skip]')!.click()

    await vi.waitFor(() => expect(find(app, 'how-row')).toBeNull())
  })
})

describe('to use and to buy', () => {
  it('shows the foods to use soon and what is left to buy', async () => {
    const app = await open()

    await vi.waitFor(() => expect(readText(find(app, 'use-soon'))).toContain('CilantroToday'))
    await vi.waitFor(() => expect(readText(find(app, 'to-buy'))).toContain('Produce1'))
  })

  it('are rows on a phone', async () => {
    const app = await open({}, 390)

    await vi.waitFor(() => expect(readText(find(app, 'use-soon'))).toContain('Cilantro in the fridge'))
    expect(readText(find(app, 'use-soon'))).toContain('Use today')
    await vi.waitFor(() => expect(readText(find(app, 'to-buy'))).toBe('1 to buy'))
  })
})

describe('the account on a phone', () => {
  it('is one press away through the picture', async () => {
    const app = await open({}, 390)
    await waitForTitle(app, 'Nothing planned')

    expect(app.root.querySelector('a[aria-label="Your account, Cook"]')!.getAttribute('href')).toBe('/account')
  })
})

describe('offline and over time', () => {
  it('shows the week kept on the device with what needs a connection off', async () => {
    weeks[monday] = [makeMeal(mealId(1), today), makeMeal(mealId(2), yesterday)]
    const first = await open()
    await waitForTitle(first, 'Lentil soup')
    await vi.waitFor(() => expect(findRequests(first, 'GET', `${base}/recipes/${soupId}`)).not.toHaveLength(0))
    await vi.waitFor(() => expect(readText(find(first, 'to-buy'))).toContain('Produce'))
    first.unmount()
    first.stop()

    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    stubViewport(1360)
    const unreachable = () => Promise.reject(new TypeError('Failed to fetch'))
    const app = await mountRoutedApp('/', Object.fromEntries(Object.keys(buildAnswers()).map((key) => [key, unreachable])), true)

    await waitForTitle(app, 'Lentil soup')
    expect(readText(find(app, 'tonight-offline'))).toBe('Offline: the plan as last read on this device.')
    expect(find(app, 'tonight-start')).not.toBeNull()
    for (const hook of ['tonight-swap', 'next-add', 'how-save', 'how-skip']) expect(find(app, hook)!.matches('[disabled]'), hook).toBe(true)
    expect(find(app, 'use-soon')).toBeNull()
    expect(find(app, 'pantry-words')).toBeNull()
    await vi.waitFor(() => expect(readText(find(app, 'to-buy'))).toContain('Produce1'))
  })

  it('says it needs a connection when nothing is kept', async () => {
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    stubViewport(390)
    const app = await mountRoutedApp('/', { 'GET /api/auth/me': () => Response.json(cook), 'GET /api/households': () => Response.json([household]) }, true)

    await vi.waitFor(() => expect(readText(app.root)).toContain('Tonight needs a connection the first time.'))
    expect(app.root.querySelector('a[aria-label="Your account, Cook"]')).not.toBeNull()
  })

  it('shows what there is when another week cannot be read', async () => {
    weeks[monday] = [makeMeal(mealId(1), today)]
    const app = await open({ [`GET ${weekPath(nextMonday)}`]: () => makeProblemResponse(500, 'broken', 'No.') })

    await waitForTitle(app, 'Lentil soup')
  })

  it('shows the new day when it is shown again after the night', async () => {
    weeks[monday] = [makeMeal(mealId(1), today), makeMeal(mealId(2), '2026-12-19', { recipeId: chiliId, title: 'Black bean chili' })]
    const app = await open()
    await waitForTitle(app, 'Lentil soup')

    setVisibility('hidden')
    vi.setSystemTime(new Date(2026, 11, 19, 7, 0))
    setVisibility('visible')

    await waitForTitle(app, 'Black bean chili')
  })

  it('shows the new day within a minute of midnight', async () => {
    weeks[monday] = [makeMeal(mealId(2), '2026-12-19', { recipeId: chiliId, title: 'Black bean chili' })]
    const app = await open()
    await waitForTitle(app, 'Nothing planned')

    vi.setSystemTime(new Date(2026, 11, 19, 0, 0))
    vi.advanceTimersByTime(60_000)

    await waitForTitle(app, 'Black bean chili')
  })
})

describe('something else tonight', () => {
  it('is the heading under the name typed, with no picture and no recipe to see', async () => {
    weeks[monday] = [makeMeal(mealId(1), today, { kind: 'Custom', recipeId: null, title: 'Frozen pizza', totalMinutes: null })]
    const app = await open()
    await waitForTitle(app, 'Frozen pizza')

    const header = app.root.querySelector('[data-tonight-header]')!
    expect(readText(header.querySelector('h1'))).toBe('Frozen pizza')
    expect(header.querySelector('img, [data-tonight-see], [data-tonight-start]')).toBeNull()
  })

  it.each([
    ['something else', { kind: 'Custom' as const, recipeId: null, title: 'Frozen pizza' }, 'Frozen pizza'],
    ['leftovers that name no meal', { kind: 'Leftovers' as const, recipeId: null, title: null }, 'Leftovers'],
  ])('says who eats %s when it is not everyone', async (_, over, heading) => {
    weeks[monday] = [makeMeal(mealId(1), today, { ...over, totalMinutes: null, everyone: false, eaterIds: [robin.id] })]
    const app = await open()
    await waitForTitle(app, heading)

    expect(readText(find(app, 'tonight-header'))).toContain('Only Robin is eating')
  })

  it('comes back under its name when it is swapped for a recipe and that is undone', async () => {
    weeks[monday] = [makeMeal(mealId(1), today, { kind: 'Custom', recipeId: null, title: 'Frozen pizza', note: 'Two of them', totalMinutes: null })]
    const app = await open()
    await waitForTitle(app, 'Frozen pizza')
    await swap(app, chiliId, 'Frozen pizza')
    await waitForTitle(app, 'Black bean chili')

    await pressUndo()

    await waitForTitle(app, 'Frozen pizza')
    expect(await findRequests(app, 'POST', `${weekPath(monday)}/meals`)[1]!.json()).toMatchObject({ kind: 'Custom', title: 'Frozen pizza', note: 'Two of them' })
  })

  it('takes the place of tonight’s recipe when chosen in Swap', async () => {
    weeks[monday] = [makeMeal(mealId(1), today)]
    const app = await open()
    await waitForTitle(app, 'Lentil soup')
    press(app, 'tonight-swap')
    await vi.waitFor(() => expect(findDialog()?.querySelector('[data-plan-add-custom]')).toBeTruthy())
    findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-custom]')!.click()
    await vi.waitFor(() => expect(document.querySelector('[data-plan-custom-form]')).not.toBeNull())

    app.type(document.querySelector<HTMLInputElement>('[data-plan-custom-form] input[name="title"]')!, 'Frozen pizza')
    document.querySelector<HTMLButtonElement>('[data-plan-custom-confirm]')!.click()

    await expectToast('Frozen pizza is planned instead of Lentil soup.')
    await vi.waitFor(() => expect(document.querySelectorAll('[role="dialog"]')).toHaveLength(0))
    expect(readText(app.root.querySelector('[data-tonight-header] h1'))).toBe('Frozen pizza')
  })
})
