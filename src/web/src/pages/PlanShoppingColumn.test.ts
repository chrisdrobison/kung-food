import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ShoppingListDetail, WeekAddedToShoppingListDetail } from '@/api'
import type { ShoppingPreview } from '@/features/planning/planningSource'
import { useLiveStore } from '@/features/live/useLiveStore'
import { clearOffline } from '@/features/offline/offlineStore'
import { createHub, hubs, resetHubs } from '@/test/liveHubFake'
import { makeProblemResponse } from '@/test/authFakes'
import {
  base,
  breadId,
  buildWeekPath,
  friday,
  holdCard,
  makeList,
  makeListItem,
  makeMeal,
  makePreview,
  makeThing,
  makeWeekPlan,
  makeWorld,
  monday,
  openMealPanel,
  openPlan,
  findMeal,
  readSentBodies,
  wednesday,
  type Answers,
  type PlanApp,
  type PlanOptions,
  type PlanWorld,
} from '@/test/planFakes'
import { findDialog, readText } from '@/test/queries'
import { householdId, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'

vi.mock('@/features/live/liveHub', () => ({ createHub: (householdId: string) => createHub(householdId) }))

const weekPath = buildWeekPath(monday)
const previewPath = `${weekPath}/shopping-list/preview`

let world: PlanWorld
let onList: ShoppingListDetail

const flour = makeListItem('i-flour', 'Flour')
const stock = makeListItem('i-stock', 'Stock')
const eggs = makeListItem('i-eggs', 'Eggs')
const bought = makeListItem('i-milk', 'Milk', { checked: true })

/** Flour is on the list, the week puts eggs on it, and a held recipe stock. */
function answerPreview(body: { mealIds: string[]; recipeId?: string }): ShoppingPreview {
  const week = body.mealIds.length > 0 ? [eggs] : []
  const held = body.recipeId ? [stock] : []
  const ticked = new Set(onList.aisles.flatMap((aisle) => aisle.items.filter((item) => item.checked).map((item) => item.id)))
  return makePreview({
    list: makeList([...[flour, bought].map((item) => ({ ...item, checked: ticked.has(item.id) })), ...week, ...held], onList.version),
    changed: week.map((item) => item.id),
    changedByRecipe: held.map((item) => item.id),
    things: [{ aisle: 'Produce', things: [makeThing('Eggs')] }],
  })
}

// Left mounted, a plan would go on asking through the next test's answers.
const mounted: PlanApp[] = []

async function open(extra: Answers = {}, options: PlanOptions = {}) {
  const app = await openPlan(
    world,
    {
      [`GET ${base}/shopping-list`]: () => Response.json(onList),
      [`GET ${base}/pantry`]: () => Response.json({ locations: [], version: 1 }),
      [`POST ${previewPath}`]: async (request) => Response.json(answerPreview((await request.json()) as { mealIds: string[]; recipeId?: string })),
      ...extra,
    },
    options,
  )
  mounted.push(app)
  return app
}

const findColumn = (app: PlanApp) => app.root.querySelector<HTMLElement>('aside[data-plan-list]')
const readColumn = (app: PlanApp, hook: string) => readText(findColumn(app)?.querySelector(`[${hook}]`))
const readItems = (app: PlanApp) => [...findColumn(app)!.querySelectorAll('[data-plan-list-item]')].map((row) => readText(row))
const readRow = (app: PlanApp) => readText(app.root.querySelector('button[data-plan-put-on]'))
const readStrip = () => {
  const strip = findDialog()?.querySelector('[data-plan-list]')
  return strip ? [readText(strip.querySelector('[data-plan-list-line]')), readText(strip.querySelector('[data-plan-list-count]'))] : null
}

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  world = makeWorld()
  world.meals = [makeMeal('m1', friday)]
  onList = makeList([flour, bought])
  resetHubs()
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the shopping list beside the week', () => {
  it('shows the things to buy with the week on them, marking those not on the list yet', async () => {
    const app = await open()

    await vi.waitFor(() => expect(readColumn(app, 'data-plan-put-on')).toBe('1 thing to put on the list'))
    expect(readColumn(app, 'data-plan-list-count')).toBe('2')
    expect(readText(findColumn(app)!.querySelector('h3'))).toBe('Produce')
    expect(readItems(app)).toEqual(['Flour1 cup', 'Not on the list yet: Eggs1 cup'])
    expect(await readSentBodies(app, 'POST', previewPath)).toContainEqual({ mealIds: ['m1'], leaveOutPantry: true })
  })

  it('is the list as it is when there is no dinner to put on, and asks for nothing', async () => {
    world.meals = [makeMeal('m1', friday, { shopped: true })]
    const app = await open()

    await vi.waitFor(() => expect(readItems(app)).toEqual(['Flour1 cup']))
    expect(readColumn(app, 'data-plan-list-line')).toBe('')
    expect(await readSentBodies(app, 'POST', previewPath)).toEqual([])
  })

  it('has no marks and cannot choose while offline', async () => {
    const app = await open()
    await vi.waitFor(() => expect(readColumn(app, 'data-plan-put-on')).toBeDefined())

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(readItems(app)).toEqual(['Flour1 cup']))
    expect(readColumn(app, 'data-plan-list-line')).toBe('')
    expect(findColumn(app)!.querySelector<HTMLButtonElement>('[data-plan-shop]')!.disabled).toBe(true)
  })

  it('says when there is nothing to buy', async () => {
    world.meals = []
    onList = makeList([bought])
    const app = await open()

    await vi.waitFor(() => expect(findColumn(app)?.textContent).toContain('Nothing to buy.'))
    expect(readColumn(app, 'data-plan-list-count')).toBe('0')
  })

  it('is the list as it is when the week cannot be put on it, and the week still works', async () => {
    const app = await open({ [`POST ${previewPath}`]: () => makeProblemResponse(500, 'unexpected', 'Something went wrong.') })

    await vi.waitFor(() => expect(readItems(app)).toEqual(['Flour1 cup']))
    await vi.waitFor(async () => expect((await readSentBodies(app, 'POST', previewPath)).length).toBeGreaterThan(0))
    expect(readColumn(app, 'data-plan-list-line')).toBe('')
    await openMealPanel(findMeal(app, 'm1'))
  })

  it('says what a held recipe adds and marks only that, until it is put back', async () => {
    const app = await open()
    await vi.waitFor(() => expect(readColumn(app, 'data-plan-put-on')).toBeDefined())

    await holdCard(app, breadId)

    await vi.waitFor(() => expect(readText(findColumn(app)!.querySelector('[role="status"]'))).toBe('Adds 1 thing'))
    expect([...findColumn(app)!.querySelectorAll('[data-marked]')].map((row) => readText(row))).toEqual(['Not on the list yet: Stock1 cup'])
    expect(readColumn(app, 'data-plan-put-on')).toBeUndefined()
    expect(app.root.querySelector('[data-plan-held]')!.textContent).not.toContain('Adds')
    expect(await readSentBodies(app, 'POST', previewPath)).toContainEqual({ mealIds: ['m1'], leaveOutPantry: true, recipeId: breadId })

    app.root.querySelector<HTMLButtonElement>('[data-plan-put-back]')!.click()

    await vi.waitFor(() => expect(readColumn(app, 'data-plan-put-on')).toBe('1 thing to put on the list'))
    expect(readColumn(app, 'data-plan-list-adds')).toBe('')
  })

  it('follows a change made elsewhere', async () => {
    const app = await open()
    await vi.waitFor(() => expect(readColumn(app, 'data-plan-list-count')).toBe('2'))
    useLiveStore().connect(() => Promise.resolve(householdId))
    await vi.waitFor(() => expect(hubs.length).toBeGreaterThan(0))
    await new Promise((done) => setTimeout(done))

    onList = makeList([{ ...flour, checked: true }, bought], 2)
    hubs.at(-1)!.emit({ entity: 'shopping-list', version: 2 })

    await vi.waitFor(() => expect(readItems(app)).toEqual(['Not on the list yet: Eggs1 cup']))
  })

  it('makes way for an open panel, which has it in one line that follows the dinners', async () => {
    const app = await open({
      [`PUT ${weekPath}/meals/m1`]: async (request) => {
        const changes = (await request.json()) as { scale: { numerator: number; denominator: number } }
        world.meals = [makeMeal('m1', friday, { scale: changes.scale })]
        return Response.json(makeWeekPlan(world.meals))
      },
      [`POST ${previewPath}`]: async (request) => {
        const body = (await request.json()) as { mealIds: string[] }
        const answer = answerPreview(body)
        const doubled = Number(world.meals[0]!.scale.numerator) > 1
        return Response.json(doubled ? { ...answer, changed: ['i-eggs', 'i-flour'] } : answer)
      },
    })
    await vi.waitFor(() => expect(readColumn(app, 'data-plan-put-on')).toBeDefined())

    await openMealPanel(findMeal(app, 'm1'))

    await vi.waitFor(() => expect(readStrip()).toEqual(['1 thing to put on the list', '2']))
    expect(findColumn(app)).toBeNull()
    findDialog()!.querySelector<HTMLButtonElement>('button[aria-label="Cook more"]')!.click()
    await vi.waitFor(() => expect(readStrip()).toEqual(['2 things to put on the list', '2']), { timeout: 3000 })
  })

  it('has the line at the foot of Suggest a dinner too', async () => {
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json({ days: [] }) })
    await vi.waitFor(() => expect(readColumn(app, 'data-plan-put-on')).toBeDefined())

    app.root.querySelector<HTMLButtonElement>('[data-plan-suggest]')!.click()

    await vi.waitFor(() => expect(readStrip()).toEqual(['1 thing to put on the list', '2']))
    expect(findColumn(app)).toBeNull()
  })

  it('is not there below 80rem, where a row says what is to put on the list and opens the panel', async () => {
    const app = await open({}, { width: 1100 })

    await vi.waitFor(() => expect(readRow(app)).toBe('1 thing to put on the list'))
    expect(findColumn(app)).toBeNull()
    app.root.querySelector<HTMLButtonElement>('button[data-plan-put-on]')!.click()

    await vi.waitFor(() => expect(findDialog()?.querySelector('[data-plan-shop-confirm]')).toBeTruthy())
  })

  it('gives focus back to Choose what to buy, which is drawn again as the panel closes', async () => {
    const app = await open()
    const findChoose = () => findColumn(app)?.querySelector<HTMLButtonElement>('[data-plan-shop]')
    await vi.waitFor(() => expect(findChoose()?.disabled).toBe(false))
    findChoose()!.focus()
    findChoose()!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelector('[data-plan-shop-confirm]')).toBeTruthy())
    expect(findColumn(app)).toBeNull()

    findDialog()!.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click()

    await vi.waitFor(() => expect(document.activeElement).toBe(findChoose()))
  })

  it('has no row and gives focus to the heading once everything is on the list', async () => {
    const answer: WeekAddedToShoppingListDetail = {
      recipesAdded: 1,
      replacedRecipeIds: [],
      shoppingListVersion: 2,
      week: makeWeekPlan([makeMeal('m1', friday, { shopped: true })]),
      leftOut: [],
    }
    const app = await open({ [`POST ${weekPath}/shopping-list`]: () => Response.json(answer) }, { width: 1100 })
    await vi.waitFor(() => expect(readRow(app)).toBeDefined())
    const row = app.root.querySelector<HTMLButtonElement>('button[data-plan-put-on]')!
    row.focus()
    row.click()
    const confirm = () => findDialog()?.querySelector<HTMLButtonElement>('[data-plan-shop-confirm]')
    await vi.waitFor(() => expect(confirm()?.disabled).toBe(false))

    confirm()!.click()

    await expectToast('1 thing is on the shopping list.')
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-plan-week-title]')))
    expect(readRow(app)).toBeUndefined()
  })

  it.each([
    [1100, 'fine', '[data-plan-held]'],
    [390, 'coarse', '[data-plan-hold-bar]'],
  ] as const)('says what a held recipe adds with the recipe itself at %i px', async (width, pointer, hook) => {
    world.meals = [makeMeal('m1', wednesday, { recipeId: soupId })]
    const app = await open({}, { width, pointer })

    await holdCard(app, breadId)

    await vi.waitFor(() => expect(readText(app.root.querySelector(`${hook} [role="status"]`))).toBe('Adds 1 thing'))
  })
})
