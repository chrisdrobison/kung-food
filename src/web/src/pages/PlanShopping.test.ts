import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PantryDetail, RecipePantryFitItem, WeekAddedToShoppingListDetail } from '@/api'
import type { ShoppingPreview } from '@/features/planning/planningSource'
import { clearOffline } from '@/features/offline/offlineStore'
import { makeProblemResponse } from '@/test/authFakes'
import {
  base,
  breadId,
  buildWeekPath,
  friday,
  makeList,
  makeListItem,
  makeMeal,
  makePreview,
  makeThing,
  makeWeekPlan,
  makeWorld,
  monday,
  openPlan,
  readSentBodies,
  riceId,
  thursday,
  tuesday,
  wednesday,
  type Answers,
  type PlanApp,
  type PlanWorld,
} from '@/test/planFakes'
import { findDialog, findRequests, readText } from '@/test/queries'
import { makeFraction, soupId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'

const weekPath = buildWeekPath(monday)
const previewPath = `${weekPath}/shopping-list/preview`
const addPath = `${weekPath}/shopping-list`
const bread = { recipeId: breadId, title: 'Soda bread' }

let world: PlanWorld
/** What the preview says for the meals it is asked for; the flour is what soup needs, the rice what bread needs. */
const answerPreview = (mealIds: string[], over: Partial<ShoppingPreview> = {}) => {
  const recipes = new Set(world.meals.filter((meal) => mealIds.includes(meal.id)).map((meal) => meal.recipeId))
  const things = [
    ...(recipes.has(soupId) ? [makeThing('Flour', ['l-flour', 'l-flour-linked'])] : []),
    ...(recipes.has(breadId) ? [makeThing('Rice', ['l-rice'], riceId), makeThing('Salt', ['l-salt'])] : []),
  ]
  return makePreview({ things: things.length > 0 ? [{ aisle: 'Produce', things }] : [], ...over })
}
const buildPreviewRoute = (over: Partial<ShoppingPreview> = {}): Answers => ({
  [`POST ${previewPath}`]: async (request) => Response.json(answerPreview(((await request.json()) as { mealIds: string[] }).mealIds, over)),
})
const added = (): WeekAddedToShoppingListDetail => ({
  recipesAdded: 2,
  replacedRecipeIds: [],
  shoppingListVersion: 5,
  week: makeWeekPlan(world.meals.map((meal) => ({ ...meal, shopped: true }))),
  leftOut: [],
})
const pantry: PantryDetail = { locations: [], version: 1 }

// Left mounted, a plan would go on asking through the next test's answers.
const mounted: PlanApp[] = []

async function open(extra: Answers = {}, preview: Partial<ShoppingPreview> = {}, width = 1360) {
  const app = await openPlan(
    world,
    {
      [`GET ${base}/shopping-list`]: () => Response.json(makeList([])),
      [`GET ${base}/pantry`]: () => Response.json(pantry),
      ...buildPreviewRoute(preview),
      [`POST ${addPath}`]: () => Response.json(added()),
      ...extra,
    },
    { width },
  )
  mounted.push(app)
  return app
}

const panel = () => findDialog()!
const listOpeners = (app: PlanApp) => [...app.root.querySelectorAll<HTMLButtonElement>('button[data-plan-shop]')]
const findMealRow = (id: string) => panel().querySelector<HTMLElement>(`[data-plan-shop-meal][data-meal-id="${id}"]`)!
const findMealBox = (id: string) => findMealRow(id).querySelector<HTMLElement>('[role="checkbox"]')!
const listThingRows = () => [...panel().querySelectorAll<HTMLElement>('[data-plan-shop-thing]')]
const findThingBox = (name: string) => listThingRows().find((row) => row.textContent!.includes(name))!.querySelector<HTMLElement>('[role="checkbox"]')!
const readThingNames = () => listThingRows().map((row) => readText(row)!.split(',')[0]!.trim())
const isTicked = (box: Element) => box.getAttribute('aria-checked') === 'true'
const confirm = () => panel().querySelector<HTMLButtonElement>('[data-plan-shop-confirm]')!
const findLeaveOutBox = () => panel().querySelector<HTMLElement>('[data-plan-shop-pantry] [role="checkbox"]')
const readPreviewBodies = (app: PlanApp) => readSentBodies(app, 'POST', previewPath)

async function openPanel(app: PlanApp) {
  await vi.waitFor(() => expect(listOpeners(app)[0]!.disabled).toBe(false))
  listOpeners(app)[0]!.focus()
  listOpeners(app)[0]!.click()
  await vi.waitFor(() => expect(findDialog()?.querySelector('[data-plan-shop-confirm]')).toBeTruthy())
}

/** Opens the panel and waits until what it reads for the ticked dinners is shown. */
async function openReadPanel(app: PlanApp) {
  await openPanel(app)
  await vi.waitFor(() => expect(panel().querySelector('[data-plan-shop-things][aria-busy="false"]')).not.toBeNull())
}

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  world = makeWorld()
  world.meals = [makeMeal('m1', wednesday), makeMeal('m2', friday, bread)]
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('what opens the shopping panel', () => {
  it('is off with the reason when the week has only eating out and a deleted recipe', async () => {
    world.meals = [makeMeal('m1', friday, { kind: 'EatingOut', recipeId: null, title: null }), makeMeal('m2', friday, { position: 1, recipeGone: true })]
    const app = await open()

    await vi.waitFor(() => expect(listOpeners(app)).toHaveLength(1))
    expect(listOpeners(app)[0]!.disabled).toBe(true)
    expect(readText(app.root.querySelector('[data-plan-shop-reason]'))).toBe('This week has no recipe to add.')
    expect(listOpeners(app)[0]!.getAttribute('aria-describedby')).toBe('plan-shop-note')
  })

  it('is off with the reason while offline', async () => {
    const app = await open()
    await vi.waitFor(() => expect(listOpeners(app)[0]!.disabled).toBe(false))

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(listOpeners(app)[0]!.disabled).toBe(true))
    expect(app.root.querySelector('[data-plan-shop-reason]')).toBeNull()
    expect(listOpeners(app)[0]!.getAttribute('aria-describedby')).toBe('plan-offline-note')
  })

  it('is in the header below 80rem and in the list beside the week from there', async () => {
    const narrow = await open({}, {}, 1100)
    await vi.waitFor(() => expect(narrow.root.querySelector('[data-plan-actions] [data-plan-shop]')).not.toBeNull())
    expect(narrow.root.querySelector('[data-plan-actions] [data-plan-shop]')!.textContent!.trim()).toBe('Add to shopping')
    mounted.splice(0).forEach((app) => app.unmount())

    const wide = await open()
    await vi.waitFor(() => expect(listOpeners(wide)).toHaveLength(1))
    expect(wide.root.querySelector('[data-plan-actions] [data-plan-shop]')).toBeNull()
    expect(listOpeners(wide)[0]!.textContent!.trim()).toBe('Choose what to buy')
  })
})

describe('choosing what to buy', () => {
  it('lists every dinner still to be cooked with its day and scale, ticking those to put on the list', async () => {
    world.meals = [
      makeMeal('m1', tuesday),
      makeMeal('m2', wednesday, bread),
      makeMeal('m3', thursday, { ...bread, scale: makeFraction(2) }),
      makeMeal('m4', friday, { recipeId: 'other', title: 'Shakshuka', shopped: true }),
      makeMeal('m5', friday, { position: 1, kind: 'EatingOut', recipeId: null, title: null }),
      makeMeal('m6', friday, { position: 2, outcome: { kind: 'Skipped' } }),
    ]
    world.fits = [
      { recipeId: soupId, missing: [], substituted: [], unrecognised: 0 } as unknown as RecipePantryFitItem,
      { recipeId: breadId, missing: ['a', 'b'], substituted: [], unrecognised: 0 } as unknown as RecipePantryFitItem,
    ]
    const app = await open()
    await openReadPanel(app)

    const rows = [...panel().querySelectorAll('[data-plan-shop-meal]')]
    expect(rows.map((row) => row.getAttribute('data-meal-id'))).toEqual(['m1', 'm2', 'm3', 'm4'])
    expect(rows.map((row) => readText(row))).toEqual([
      'Lentil soup, Tue 15Have it all',
      'Soda bread, Tonight2 to buy',
      'Soda bread, Thu 17 · 2×2 to buy',
      'Shakshuka, Fri 18Added',
    ])
    expect(rows.map((row) => isTicked(row.querySelector('[role="checkbox"]')!))).toEqual([false, true, true, false])
  })

  it('shows what the ticked dinners need under its type, and asks again when a dinner is unticked', async () => {
    const app = await open()
    await openReadPanel(app)

    expect((await readPreviewBodies(app)).at(-1)).toEqual({ mealIds: ['m1', 'm2'], leaveOutPantry: true })
    expect(readText(panel().querySelector('h4'))).toBe('Produce')
    expect(readThingNames()).toEqual(['Flour', 'Rice', 'Salt'])
    expect(readText(listThingRows()[0]!)).toBe('Flour, 1 cup')
    expect(confirm().textContent!.trim()).toBe('Add 3 things')

    findMealBox('m2').click()

    await vi.waitFor(() => expect(readThingNames()).toEqual(['Flour']))
    expect(confirm().textContent!.trim()).toBe('Add 1 thing')
  })

  it('keeps a thing unticked when the dinners change, and adds without its lines', async () => {
    let sent: unknown = null
    let listReads = 0
    const app = await open({
      [`GET ${base}/shopping-list`]: () => {
        listReads += 1
        return Response.json(makeList([]))
      },
      [`POST ${addPath}`]: async (request) => {
        sent = await request.json()
        return Response.json(added())
      },
    })
    await openReadPanel(app)

    findThingBox('Flour').click()
    await vi.waitFor(() => expect(confirm().textContent!.trim()).toBe('Add 2 things'))
    findMealBox('m2').click()
    await vi.waitFor(() => expect(readThingNames()).toEqual(['Flour']))
    findMealBox('m2').click()
    await vi.waitFor(() => expect(readThingNames()).toEqual(['Flour', 'Rice', 'Salt']))
    expect(isTicked(findThingBox('Flour'))).toBe(false)
    const readsBefore = listReads
    confirm().click()

    await expectToast('2 things are on the shopping list.')
    expect(sent).toEqual({ mealIds: ['m1', 'm2'], leaveOutPantry: false, leftOut: ['l-flour', 'l-flour-linked'] })
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(listReads).toBeGreaterThan(readsBefore))
  })

  it('leaves out what the pantry has, unless unticked, when the pantry holds something', async () => {
    let sent: unknown = null
    const app = await open(
      {
        [`POST ${addPath}`]: async (request) => {
          sent = await request.json()
          return Response.json(added())
        },
      },
      { stocked: true },
    )
    await openReadPanel(app)

    expect(isTicked(findLeaveOutBox()!)).toBe(true)
    expect(readText(panel().querySelector('[data-plan-shop-pantry]'))).toContain('Leave out what we have')
    panel().querySelector<HTMLButtonElement>('[data-plan-shop-pantry] [data-info]')!.click()
    await vi.waitFor(() =>
      expect(readText(document.body.querySelector('[data-info-content]'))).toBe(
        'So you do not buy what you already have. Foods in your pantry stay off the list. So do staples such as salt and oil, unless your pantry says they are out. It does not check that you have enough.',
      ),
    )

    findLeaveOutBox()!.click()
    await vi.waitFor(async () => expect((await readPreviewBodies(app)).at(-1)).toMatchObject({ leaveOutPantry: false }))
    await vi.waitFor(() => expect(confirm().disabled).toBe(false))
    confirm().click()

    await vi.waitFor(() => expect(sent).toMatchObject({ leaveOutPantry: false }))
  })

  it('asks to leave the pantry out when it adds with the box ticked', async () => {
    let sent: unknown = null
    const app = await open(
      {
        [`POST ${addPath}`]: async (request) => {
          sent = await request.json()
          return Response.json(added())
        },
      },
      { stocked: true },
    )
    await openReadPanel(app)
    confirm().click()

    await vi.waitFor(() => expect(sent).toEqual({ mealIds: ['m1', 'm2'], leaveOutPantry: true, leftOut: [] }))
  })

  it('has no box when the pantry holds nothing', async () => {
    const app = await open()
    await openReadPanel(app)

    expect(panel().querySelector('[data-plan-shop-pantry]')).toBeNull()
  })

  it('names what the pantry leaves off, and the recipes whose share of the list is replaced', async () => {
    const onList = makeList([makeListItem('i1', 'Flour', { contributions: [{ id: 'c1', lineText: '1 cup flour', scale: makeFraction(1), recipeId: breadId, recipeTitle: 'Soda bread' }] })])
    const app = await open({ [`GET ${base}/shopping-list`]: () => Response.json(onList) }, { leftOut: [{ name: 'Rice', low: true }, { name: 'Eggs', low: false }] })
    await openReadPanel(app)

    expect(readText(panel().querySelector('[data-plan-shop-left-out]'))).toBe('Left out, in the pantry: rice (low), eggs.')
    expect(readText(panel().querySelector('[data-plan-shop-replaces]'))).toBe('Already on the list and replaced: Soda bread.')
  })

  it('says to choose a dinner when none is ticked, and that you have everything when nothing is needed', async () => {
    const app = await open({ [`POST ${previewPath}`]: () => Response.json(makePreview()) })
    await openReadPanel(app)
    expect(panel().textContent).toContain('You have everything.')
    expect(confirm().disabled).toBe(true)

    findMealBox('m1').click()
    findMealBox('m2').click()

    await vi.waitFor(() => expect(panel().textContent).toContain('Choose a dinner.'))
    expect(panel().textContent).not.toContain('You have everything.')
    expect(confirm().disabled).toBe(true)
  })

  it('says why it could not read what to buy, adds nothing, and reads again', async () => {
    let failing = true
    const app = await open({
      [`POST ${previewPath}`]: () => (failing ? makeProblemResponse(404, 'no-such-planned-meal', 'There is no meal with that id.') : Response.json(answerPreview(['m1']))),
    })
    await openPanel(app)

    await vi.waitFor(() => expect(readText(panel().querySelector('[role="alert"]'))).toContain('There is no meal with that id.'))
    expect(confirm().disabled).toBe(true)
    failing = false
    panel().querySelector<HTMLButtonElement>('[data-plan-shop-retry]')!.click()

    await vi.waitFor(() => expect(readThingNames()).toEqual(['Flour']))
    expect(confirm().disabled).toBe(false)
  })

  it('tells why the add was refused and stays open', async () => {
    const app = await open({ [`POST ${addPath}`]: () => makeProblemResponse(404, 'no-such-planned-meal', 'There is no meal with that id.') })
    await openReadPanel(app)

    confirm().click()

    await vi.waitFor(() => expect(readToasts()).toEqual([expect.stringContaining('There is no meal with that id.')]))
    expect(findDialog()!.querySelector('[data-plan-shop-confirm]')).not.toBeNull()
  })

  it('does not send a dinner that was removed elsewhere while it was open', async () => {
    let sent: unknown = null
    const app = await open({
      [`POST ${addPath}`]: async (request) => {
        sent = await request.json()
        return Response.json(added())
      },
    })
    await openReadPanel(app)
    const reads = findRequests(app, 'GET', weekPath).length

    world.meals = [world.meals[0]!]
    // Coming back online reads the week again.
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))
    await app.settle()
    vi.stubGlobal('navigator', { ...navigator, onLine: true })
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(findRequests(app, 'GET', weekPath).length).toBeGreaterThan(reads))
    await vi.waitFor(() => expect(readThingNames()).toEqual(['Flour']))
    await vi.waitFor(() => expect(confirm().disabled).toBe(false))
    confirm().click()

    await vi.waitFor(() => expect(sent).toMatchObject({ mealIds: ['m1'] }))
  })

  it('gives focus back to what opened it, or to the heading when that is gone', async () => {
    const app = await open({}, {}, 1100)
    await openReadPanel(app)
    const opener = listOpeners(app)[0]!

    ;[...panel().querySelectorAll('button')].find((button) => button.textContent!.trim() === 'Cancel')!.click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(opener))
  })
})
