import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { base, breadId, buildWeekPath, findCard, findDay, findMeal, findMealButton, friday, holdCard, listMealTitles, makeMeal, makeRecipeItem, makeWeekPlan, makeWorld, monday, openPlan, pressUndo, readSentBodies, robin, sam, thursday, tuesday, wednesday, type PlanApp, type PlanWorld } from '@/test/planFakes'
import { findDialog, findRequests, readText } from '@/test/queries'
import { makeFraction, soup, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'

const meals = () => `${buildWeekPath(monday)}/meals`

let world: PlanWorld

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  world = makeWorld()
  world.recipes = [makeRecipeItem(soupId, 'Lentil soup'), makeRecipeItem(breadId, 'Soda bread', { totalMinutes: 45 })]
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

const answerWeek = () => Response.json(makeWeekPlan(world.meals))

/** Answers adding, removing and placing meals as the server would, on the world's meals. */
function answerChanges(ids: string[] = ['m1', 'm2', 'm3', 'm9']) {
  let added = 0
  const add = async (request: Request) => {
    const body = (await request.json()) as { day: string; recipeId?: string; kind: PlannedMealDetail['kind'] }
    const title = world.recipes.find((recipe) => recipe.id === body.recipeId)?.title
    const position = world.meals.filter((meal) => meal.day === body.day).length
    world.meals = [...world.meals, makeMeal(`n${++added}`, body.day, { ...body, position, title } as Partial<PlannedMealDetail>)]
    return answerWeek()
  }
  const removals = [...ids, 'n1', 'n2', 'n3'].map((id) => [
    `DELETE ${meals()}/${id}`,
    () => {
      world.meals = world.meals.filter((meal) => meal.id !== id && meal.leftoversOf !== id)
      return answerWeek()
    },
  ])
  const places = [...ids, 'n1', 'n2'].map((id) => [
    `PUT ${meals()}/${id}/place`,
    async (request: Request) => {
      const { day, position } = (await request.json()) as { day: string; position: number }
      world.meals = world.meals.map((meal) => (meal.id === id ? { ...meal, day, position } : meal))
      return answerWeek()
    },
  ])
  return { [`POST ${meals()}`]: add, ...Object.fromEntries(removals), ...Object.fromEntries(places) }
}

const listCards = (app: PlanApp) => [...app.root.querySelectorAll('[data-plan-card]')].map((card) => card.getAttribute('data-recipe-id'))
const press = (element: Element) => (element as HTMLElement).click()

describe('the shelf', () => {
  it('lists the recipes the week does not hold, with their time and what the pantry says', async () => {
    world.meals = [makeMeal('m1', tuesday)]
    world.fits = [{ recipeId: breadId, missing: ['flour'], substituted: [], unrecognised: 0, useSoon: [] }]
    const app = await openPlan(world)

    await vi.waitFor(() => expect(listCards(app)).toEqual([breadId]))
    const card = findCard(app, breadId)!
    expect(readText(card)).toContain('45 min')
    await vi.waitFor(() => expect(readText(card)).toContain('1 to buy'))
    expect(app.root.querySelector('[data-plan-shelf] a[href="/recipes"]')!.textContent).toContain('All recipes')
  })

  it('narrows with one chip at a time and says when nothing fits', async () => {
    const app = await openPlan(world)
    await vi.waitFor(() => expect(listCards(app)).toHaveLength(2))
    const chips = () => [...app.root.querySelectorAll<HTMLButtonElement>('[data-plan-shelf-chip]')]
    expect(chips().map((chip) => chip.textContent!.trim())).toEqual(['All', '30 min or less'])

    chips()[1]!.click()

    await vi.waitFor(() => expect(listCards(app)).toEqual([]))
    expect(app.root.querySelector('[data-plan-shelf]')!.textContent).toContain('No recipe fits.')
    expect(chips().map((chip) => chip.getAttribute('aria-pressed'))).toEqual(['false', 'true'])
  })

  it('offers Have it all only when the pantry holds something', async () => {
    world.fits = [{ recipeId: soupId, missing: [], substituted: [], unrecognised: 0, useSoon: [] }]
    const app = await openPlan(world)

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-shelf-chip="have"]')).not.toBeNull())
    press(app.root.querySelector('[data-plan-shelf-chip="have"]')!)
    await vi.waitFor(() => expect(listCards(app)).toEqual([soupId]))
    expect(readText(findCard(app, soupId))).toContain('Have it all')
  })

  it('says there is nothing to plan yet', async () => {
    world.recipes = []
    const app = await openPlan(world)

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-shelf]')?.textContent).toContain('There are no recipes to plan yet.'))
    expect(app.root.querySelector('[data-plan-shelf]')!.textContent).toContain('Go to recipes')
  })

  it('is not there for a week that is over', async () => {
    const app = await openPlan(world, {}, { path: '/plan/2026-12-07' })

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-week]')!.getAttribute('data-week')).toBe('2026-12-07'))
    expect(app.root.querySelector('[data-plan-shelf]')).toBeNull()
  })
})

describe('placing a held recipe', () => {
  it('holds on a press, says where it may go and lets go on a second press, Put it back and Escape', async () => {
    world.recipes = [makeRecipeItem(soupId, 'Lentil soup', { verdicts: [{ eaterId: robin.id, eaterName: 'Robin', verdict: 'Tolerated', cookedOn: '2026-12-01' }] })]
    const app = await openPlan(world, {
      [`GET ${base}/recipes/${soupId}`]: () =>
        Response.json({ ...soup, foodConflicts: [{ eaterId: robin.id, eaterName: 'Robin', food: 'sesame', foodName: 'Sesame', kind: 'Allergy', lineIds: [] }] }),
    })
    const held = () => app.root.querySelector<HTMLElement>('[data-plan-held]')

    await holdCard(app, soupId)
    await vi.waitFor(() => expect(readText(held())).toContain('Robin: sesame'))
    expect(readText(held())).toContain('Drop Lentil soup on a day, or click one.')
    expect(readText(held())).toContain('Tolerated')
    expect(readText(held())).toContain('Allergy.')
    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-plan-announcement]'))).toContain('Robin: sesame'))

    findCard(app, soupId)!.click()
    await vi.waitFor(() => expect(held()).toBeNull())

    await holdCard(app, soupId)
    press(app.root.querySelector('[data-plan-put-back]')!)
    await vi.waitFor(() => expect(held()).toBeNull())

    await holdCard(app, soupId)
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
    await vi.waitFor(() => expect(held()).toBeNull())
  })

  it('keeps holding when the week changes', async () => {
    const app = await openPlan(world)
    await holdCard(app, soupId)

    press(app.root.querySelector('[data-plan-next]')!)

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-week]')!.getAttribute('data-week')).toBe('2026-12-21'))
    await vi.waitFor(() => expect(findCard(app, soupId)?.getAttribute('aria-pressed')).toBe('true'))
  })

  it('plans it on an empty day, lets it go, puts focus on the meal and takes it back with Undo', async () => {
    const app = await openPlan(world, answerChanges())
    await holdCard(app, soupId)
    const add = findDay(app, friday).querySelector<HTMLButtonElement>('[data-plan-add]')!
    expect(add.getAttribute('aria-label')).toBe('Put Lentil soup on Friday 18 December')

    add.click()

    await vi.waitFor(() => expect(listMealTitles(app, friday)).toEqual(['Lentil soup']))
    await expectToast('Lentil soup is planned for Friday 18.')
    expect(await readSentBodies(app, 'POST', meals())).toEqual([{ day: friday, kind: 'Recipe', recipeId: soupId }])
    expect(app.root.querySelector('[data-plan-held]')).toBeNull()
    await vi.waitFor(() => expect(document.activeElement).toBe(findMealButton(app, 'n1')))

    await pressUndo()
    await vi.waitFor(() => expect(listMealTitles(app, friday)).toEqual([]))
  })

  it('swaps a dinner that is today or later, for the same people, and Undo brings back the old one with its scale and note', async () => {
    world.meals = [makeMeal('m1', thursday, { recipeId: breadId, title: 'Soda bread', scale: makeFraction(2), eaterIds: [sam.id], everyone: false, note: 'Mild' })]
    const app = await openPlan(world, answerChanges())
    await holdCard(app, soupId)
    expect(findMealButton(app, 'm1').getAttribute('aria-label')).toBe('Swap Soda bread for Lentil soup on Thursday 17 December')
    expect(readText(findMeal(app, 'm1'))).toContain('Swap')

    findMealButton(app, 'm1').click()

    await vi.waitFor(() => expect(listMealTitles(app, thursday)).toEqual(['Lentil soup']))
    await expectToast('Lentil soup is planned instead of Soda bread.')
    expect((await readSentBodies(app, 'POST', meals()))[0]).toEqual({ day: thursday, kind: 'Recipe', recipeId: soupId, eaterIds: [sam.id] })

    await pressUndo()
    await vi.waitFor(() => expect(listMealTitles(app, thursday)).toEqual(['Soda bread']))
    expect((await readSentBodies(app, 'POST', meals()))[1]).toEqual({ day: thursday, kind: 'Recipe', recipeId: breadId, scale: makeFraction(2), eaterIds: [sam.id], note: 'Mild' })
  })

  it.each([
    ['cooked', { outcome: { kind: 'Cooked' as const, verdicts: [] } }, wednesday],
    ['of a past day', {}, tuesday],
  ])('adds beside a meal that is %s', async (_, over, date) => {
    world.meals = [makeMeal('m1', date, { recipeId: breadId, title: 'Soda bread', ...over })]
    const app = await openPlan(world, answerChanges())
    await holdCard(app, soupId)
    expect(readText(findMeal(app, 'm1'))).toContain('Put here')

    findMealButton(app, 'm1').click()

    await vi.waitFor(() => expect(listMealTitles(app, date)).toEqual(['Soda bread', 'Lentil soup']))
    expect(findRequests(app, 'DELETE', `${meals()}/m1`)).toHaveLength(0)
  })

  it('adds with the + of a day that has a meal', async () => {
    world.meals = [makeMeal('m1', friday, { recipeId: breadId, title: 'Soda bread' })]
    const app = await openPlan(world, answerChanges())
    await holdCard(app, soupId)

    press(findDay(app, friday).querySelector('[data-plan-add]')!)

    await vi.waitFor(() => expect(listMealTitles(app, friday)).toEqual(['Soda bread', 'Lentil soup']))
    expect(findDialog()).toBeNull()
  })

  it('asks before swapping a dinner with leftovers, names their days and offers no Undo', async () => {
    world.meals = [
      makeMeal('m1', thursday, { recipeId: breadId, title: 'Soda bread', leftoverIds: ['m2'] }),
      makeMeal('m2', friday, { kind: 'Leftovers', leftoversOf: 'm1', title: 'Soda bread', recipeId: breadId }),
    ]
    const app = await openPlan(world, answerChanges())
    await holdCard(app, soupId)

    findMealButton(app, 'm1').click()

    await vi.waitFor(() => expect(findDialog()?.textContent).toContain('Its 1 leftover goes with it: Friday 18 December.'))
    expect(findRequests(app, 'POST', meals())).toHaveLength(0)
    ;[...findDialog()!.querySelectorAll('button')].find((button) => button.textContent!.trim() === 'Swap')!.click()

    await expectToast('Lentil soup is planned instead of Soda bread.')
    expect([...document.querySelectorAll('[role="region"] li button')].map((button) => button.textContent!.trim())).not.toContain('Undo')
    await vi.waitFor(() => expect(listMealTitles(app, friday)).toEqual([]))
  })

  it('moves focus to today’s first place when a card is pressed with the keyboard', async () => {
    world.meals = [makeMeal('m1', wednesday, { recipeId: breadId, title: 'Soda bread' })]
    const app = await openPlan(world)
    await vi.waitFor(() => expect(findCard(app, soupId)).not.toBeNull())

    findCard(app, soupId)!.dispatchEvent(new MouseEvent('click', { bubbles: true, detail: 0 }))

    await vi.waitFor(() => expect(document.activeElement).toBe(findMealButton(app, 'm1')))
  })
})

const fire = (element: Element, type: string) => element.dispatchEvent(new Event(type, { bubbles: true, cancelable: true }))

describe('dragging', () => {
  it('plans a dragged card on the day it is let go on, saying so under the pointer', async () => {
    const app = await openPlan(world, answerChanges())
    await vi.waitFor(() => expect(findCard(app, soupId)).not.toBeNull())
    const card = findCard(app, soupId)!.closest('[draggable="true"]')!

    fire(card, 'dragstart')
    await vi.waitFor(() => expect(findCard(app, soupId)!.getAttribute('aria-pressed')).toBe('true'))
    fire(findDay(app, friday), 'dragover')
    await vi.waitFor(() => expect(readText(findDay(app, friday))).toContain('Let go to plan it'))
    fire(findDay(app, friday), 'drop')

    await vi.waitFor(() => expect(listMealTitles(app, friday)).toEqual(['Lentil soup']))
    await expectToast('Lentil soup is planned for Friday 18.')
  })

  it('swaps a dinner a card is let go on', async () => {
    world.meals = [makeMeal('m1', thursday, { recipeId: breadId, title: 'Soda bread' })]
    const app = await openPlan(world, answerChanges())
    await vi.waitFor(() => expect(findCard(app, soupId)).not.toBeNull())
    fire(findCard(app, soupId)!.closest('[draggable="true"]')!, 'dragstart')
    await vi.waitFor(() => expect(findCard(app, soupId)!.getAttribute('aria-pressed')).toBe('true'))

    fire(findMealButton(app, 'm1'), 'dragover')
    await vi.waitFor(() => expect(readText(findMeal(app, 'm1'))).toContain('Let go to swap'))
    fire(findMealButton(app, 'm1'), 'drop')

    await vi.waitFor(() => expect(listMealTitles(app, thursday)).toEqual(['Lentil soup']))
  })

  it('lets a card go when the drag ends nowhere', async () => {
    const app = await openPlan(world)
    await vi.waitFor(() => expect(findCard(app, soupId)).not.toBeNull())
    const card = findCard(app, soupId)!.closest('[draggable="true"]')!

    fire(card, 'dragstart')
    await vi.waitFor(() => expect(findCard(app, soupId)!.getAttribute('aria-pressed')).toBe('true'))
    fire(card, 'dragend')

    await vi.waitFor(() => expect(findCard(app, soupId)!.getAttribute('aria-pressed')).toBe('false'))
  })

  it('moves a planned meal to another day, last there, and Undo puts it back', async () => {
    world.meals = [makeMeal('m1', thursday, { recipeId: breadId, title: 'Soda bread' }), makeMeal('m2', friday)]
    const app = await openPlan(world, answerChanges())

    fire(findMealButton(app, 'm1').closest('[draggable="true"]')!, 'dragstart')
    await new Promise((resolve) => setTimeout(resolve, 0))
    fire(findDay(app, friday), 'dragover')
    fire(findDay(app, friday), 'drop')

    await expectToast('Soda bread moved to Friday 18.')
    expect(await readSentBodies(app, 'PUT', `${meals()}/m1/place`)).toEqual([{ day: friday, position: 1 }])
    await pressUndo()
    await vi.waitFor(async () => expect((await readSentBodies(app, 'PUT', `${meals()}/m1/place`))[1]).toEqual({ day: thursday, position: 0 }))
  })

  it('does not let leftovers go before their meal', async () => {
    world.meals = [
      makeMeal('m1', thursday, { recipeId: breadId, title: 'Soda bread', leftoverIds: ['m2'] }),
      makeMeal('m2', friday, { kind: 'Leftovers', leftoversOf: 'm1', title: 'Soda bread', recipeId: breadId }),
    ]
    const app = await openPlan(world, answerChanges())

    fire(findMealButton(app, 'm2').closest('[draggable="true"]')!, 'dragstart')
    await new Promise((resolve) => setTimeout(resolve, 0))
    const taken = !fire(findDay(app, tuesday), 'dragover')
    fire(findDay(app, tuesday), 'drop')

    expect(taken).toBe(false)
    expect(findRequests(app, 'PUT', `${meals()}/m2/place`)).toHaveLength(0)
  })

  it('has nothing to drag with a finger', async () => {
    world.meals = [makeMeal('m1', thursday)]
    const app = await openPlan(world, {}, { pointer: 'coarse' })
    await vi.waitFor(() => expect(findCard(app, breadId)).not.toBeNull())

    expect(app.root.querySelector('[draggable="true"]')).toBeNull()
  })
})

describe('on a phone', () => {
  it('shows the held recipe in a bar above the shelf, with the lowest verdict and a ×', async () => {
    world.recipes = [
      makeRecipeItem(soupId, 'Lentil soup', {
        verdicts: [
          { eaterId: sam.id, eaterName: 'Sam', verdict: 'Loved', cookedOn: '2026-12-01' },
          { eaterId: robin.id, eaterName: 'Robin', verdict: 'Tolerated', cookedOn: '2026-12-01' },
        ],
      }),
    ]
    const app = await openPlan(world, {}, { width: 390, pointer: 'coarse' })

    await holdCard(app, soupId)

    const bar = app.root.querySelector('[data-plan-hold-bar]')!
    expect(readText(bar)).toContain('Where should Lentil soup go?')
    expect(readText(bar)).toContain('Robin tolerated it')
    expect(app.root.querySelector('[data-plan-shelf-chip]')).toBeNull()
    press(bar.querySelector('button[aria-label="Put it back"]')!)
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-hold-bar]')).toBeNull())
  })
})
