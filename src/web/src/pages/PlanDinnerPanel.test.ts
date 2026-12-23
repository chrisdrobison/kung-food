import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { base, breadId, buildWeekPath, findDay, findMeal, findMealButton, friday, listMealTitles, makeMeal, makeRecipeItem, makeWeekPlan, makeWorld, monday, openPlan, pressUndo, readSentBodies, robin, sam, thursday, tuesday, type PlanApp, type PlanWorld } from '@/test/planFakes'
import { findDialog, findRequests, readText } from '@/test/queries'
import { makeFraction, makeLine, soup, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'

const meals = () => `${buildWeekPath(monday)}/meals`

const recipe = {
  ...soup,
  yield: { amount: makeFraction(4), amountTo: null, unit: null },
  ingredientGroups: [
    {
      id: 'g1',
      name: null,
      lines: [makeLine('cream', { quantity: makeFraction(1, 2), unit: 'lb', food: 'sour cream' }), makeLine('onion', { food: 'onion' })],
    },
  ],
}
const fit = {
  stocked: true,
  missing: ['sour cream'],
  substituted: [],
  unrecognised: 0,
  useSoon: [],
  lines: [
    { lineId: 'cream', fit: 'ToBuy', substitute: null, similar: [], low: false },
    { lineId: 'onion', fit: 'OnHand', substitute: null, similar: [], low: false },
  ],
}

let world: PlanWorld

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  world = makeWorld()
  world.meals = [makeMeal('m1', thursday, { totalMinutes: 40 })]
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

const answerWeek = () => Response.json(makeWeekPlan(world.meals))
const facts = () => ({
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(recipe),
  [`GET ${base}/pantry/recipes/${soupId}`]: () => Response.json(fit),
})

/** Answers a change to a meal as the server would. */
function answerEdit(id: string) {
  return {
    [`PUT ${meals()}/${id}`]: async (request: Request) => {
      const changes = (await request.json()) as Partial<PlannedMealDetail>
      world.meals = world.meals.map((meal) => (meal.id === id ? { ...meal, ...changes, everyone: changes.eaterIds!.length === 2 } : meal))
      return answerWeek()
    },
  }
}

const panel = () => document.body.querySelector<HTMLElement>('[data-dinner-panel]')
const inPanel = <T extends HTMLElement = HTMLButtonElement>(selector: string) => findDialog()!.querySelector<T>(selector)!
const press = (element: Element) => (element as HTMLElement).click()
const wait = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms))

async function openMeal(app: PlanApp, id: string) {
  await vi.waitFor(() => expect(findMealButton(app, id)).not.toBeNull())
  findMealButton(app, id).click()
  await vi.waitFor(() => expect(panel()).not.toBeNull())
}

describe('the dinner panel', () => {
  it('names the dinner, its day, time and verdicts, what it needs at the planned scale, and what it makes', async () => {
    world.recipes = [makeRecipeItem(soupId, 'Lentil soup', { verdicts: [{ eaterId: sam.id, eaterName: 'Sam', verdict: 'Loved', cookedOn: '2026-12-01' }] })]
    world.meals = [makeMeal('m1', thursday, { totalMinutes: 70, scale: makeFraction(2) })]
    const app = await openPlan(world, facts())

    await openMeal(app, 'm1')

    const dialog = readText(findDialog())!
    expect(dialog).toContain('Lentil soup')
    expect(dialog).toContain('Thursday 17 · 1 hr 10 min')
    expect(dialog).toContain('Sam loved it')
    await vi.waitFor(() => expect([...findDialog()!.querySelectorAll('[data-to-buy-row]')].map(readText)).toEqual(['Sour cream 1 lb']))
    expect(readText(findDialog())).toContain('You have onion.')
    expect(readText(findDialog())).toContain('8 servings')
    expect(inPanel<HTMLAnchorElement>('[data-dinner-see]').getAttribute('href')).toBe(`/recipes/${soupId}`)
    expect(inPanel<HTMLAnchorElement>('[data-dinner-cook]').getAttribute('href')).toBe(`/recipes/${soupId}/cook?scale=2&week=2026-12-14&meal=m1`)
    expect(findMealButton(app, 'm1').getAttribute('aria-expanded')).toBe('true')
  })

  it('shows another meal when one is pressed, and closes when the week changes', async () => {
    world.meals = [makeMeal('m1', thursday), makeMeal('m2', friday, { recipeId: breadId, title: 'Soda bread' })]
    const app = await openPlan(world, facts())
    await openMeal(app, 'm1')

    findMealButton(app, 'm2').click()
    await vi.waitFor(() => expect(readText(findDialog())).toContain('Friday 18'))
    expect(document.body.querySelectorAll('[role="dialog"]')).toHaveLength(1)

    press(app.root.querySelector('[data-plan-next]')!)
    await vi.waitFor(() => expect(panel()).toBeNull())
  })

  it('saves two quick presses once, with the last scale and the note, half a second after the last', async () => {
    const app = await openPlan(world, { ...facts(), ...answerEdit('m1') })
    await openMeal(app, 'm1')

    inPanel('button[aria-label="Cook more"]').click()
    inPanel('button[aria-label="Cook more"]').click()
    app.type(inPanel<HTMLInputElement>('textarea'), 'Mild')
    await vi.waitFor(() => expect(readText(inPanel('[data-scale-value]'))).toBe('2×'))
    expect(findRequests(app, 'PUT', `${meals()}/m1`)).toHaveLength(0)

    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${meals()}/m1`)).toHaveLength(1), { timeout: 2000 })
    await wait(600)
    expect(await readSentBodies(app, 'PUT', `${meals()}/m1`)).toEqual([{ scale: makeFraction(2), eaterIds: [sam.id, robin.id], note: 'Mild' }])
    await vi.waitFor(() => expect(readText(findMeal(app, 'm1').querySelector('[data-planned-scale]'))).toBe('2×'))
  })

  it('turns Cook less off at a half', async () => {
    world.meals = [makeMeal('m1', thursday, { scale: makeFraction(1, 2) })]
    const app = await openPlan(world, facts())
    await openMeal(app, 'm1')

    expect(readText(inPanel('[data-scale-value]'))).toBe('½×')
    expect(inPanel('button[aria-label="Cook less"]').disabled).toBe(true)
    expect(inPanel('button[aria-label="Cook more"]').disabled).toBe(false)
  })

  it('goes back and says why when a save fails', async () => {
    const app = await openPlan(world, {
      ...facts(),
      [`PUT ${meals()}/m1`]: () =>
        Response.json({ title: 'No', status: 409, detail: 'That could not be saved.' }, { status: 409, headers: { 'Content-Type': 'application/problem+json' } }),
    })
    await openMeal(app, 'm1')

    inPanel('button[aria-label="Cook more"]').click()

    await expectToast('That could not be saved.')
    await vi.waitFor(() => expect(readText(inPanel('[data-scale-value]'))).toBe('1×'))
  })

  it('saves at once on closing, and never writes one meal’s changes to another', async () => {
    world.meals = [makeMeal('m1', thursday), makeMeal('m2', friday)]
    const app = await openPlan(world, { ...facts(), ...answerEdit('m1'), ...answerEdit('m2') })
    await openMeal(app, 'm1')

    inPanel('button[aria-label="Cook more"]').click()
    findMealButton(app, 'm2').click()
    await vi.waitFor(() => expect(readText(findDialog())).toContain('Friday 18'))
    inPanel('button[aria-label="Cook less"]').click()
    ;[...findDialog()!.querySelectorAll('button')].find((button) => button.getAttribute('aria-label') === 'Close')!.click()

    await vi.waitFor(() => expect(panel()).toBeNull())
    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${meals()}/m2`)).toHaveLength(1), { timeout: 300 })
    expect((await readSentBodies(app, 'PUT', `${meals()}/m1`)).map((body) => body.scale)).toEqual([makeFraction(3, 2)])
    expect((await readSentBodies(app, 'PUT', `${meals()}/m2`)).map((body) => body.scale)).toEqual([makeFraction(1, 2)])
  })

  it('keeps the last eater on, and removes an eater’s warnings with no Save', async () => {
    const conflict = { eaterId: robin.id, eaterName: 'Robin', food: 'sesame', foodName: 'Sesame', kind: 'Allergy' as const, lineIds: [] }
    world.meals = [makeMeal('m1', thursday, { foodConflicts: [conflict] })]
    const app = await openPlan(world, {
      ...facts(),
      [`PUT ${meals()}/m1`]: () => {
        world.meals = [makeMeal('m1', thursday, { eaterIds: [sam.id], everyone: false })]
        return answerWeek()
      },
    })
    await openMeal(app, 'm1')
    expect(readText(inPanel('[data-planned-conflict]'))).toBe('Contains sesame: Robin is allergic.')

    inPanel(`[data-dinner-eater][data-eater-id="${robin.id}"]`).click()

    await vi.waitFor(() => expect(readText(findMeal(app, 'm1').querySelector('[data-planned-eaters]'))).toBe('Eating: Sam'), { timeout: 2000 })
    expect(findDialog()!.querySelector('[data-planned-conflict]')).toBeNull()
    expect(findMeal(app, 'm1').querySelector('[data-planned-conflicts]')).toBeNull()
    inPanel(`[data-dinner-eater][data-eater-id="${sam.id}"]`).click()
    await wait(0)
    expect(inPanel(`[data-dinner-eater][data-eater-id="${sam.id}"]`).getAttribute('aria-pressed')).toBe('true')
  })

  it('moves a meal by choosing the day, after saving what was changed', async () => {
    const app = await openPlan(world, {
      ...facts(),
      ...answerEdit('m1'),
      [`PUT ${meals()}/m1/place`]: () => {
        world.meals = [makeMeal('m1', friday)]
        return answerWeek()
      },
    })
    await openMeal(app, 'm1')
    inPanel('button[aria-label="Cook more"]').click()

    inPanel('[data-dinner-move]').click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-plan-move-form]')).not.toBeNull())
    const select = document.body.querySelector<HTMLSelectElement>('[data-plan-move-day] select')!
    select.value = friday
    select.dispatchEvent(new Event('change', { bubbles: true }))
    press(document.body.querySelector('[data-plan-move-confirm]')!)

    await vi.waitFor(() => expect(listMealTitles(app, friday)).toEqual(['Lentil soup']))
    expect(app.requests.filter((r) => r.method === 'PUT').map((r) => new URL(r.url).pathname)).toEqual([`${meals()}/m1`, `${meals()}/m1/place`])
  })

  it('removes a meal, and Undo puts it back with its people, scale, note and place', async () => {
    world.meals = [
      makeMeal('m1', thursday, { scale: makeFraction(2), eaterIds: [sam.id], everyone: false, note: 'Mild' }),
      makeMeal('m2', thursday, { position: 1, recipeId: breadId, title: 'Soda bread' }),
    ]
    let added: unknown = null
    const app = await openPlan(world, {
      ...facts(),
      [`DELETE ${meals()}/m1`]: () => {
        world.meals = world.meals.filter((meal) => meal.id !== 'm1').map((meal) => ({ ...meal, position: 0 }))
        return answerWeek()
      },
      [`POST ${meals()}`]: async (request) => {
        added = await request.json()
        world.meals = [...world.meals, makeMeal('n1', thursday, { position: 1 })]
        return answerWeek()
      },
      [`PUT ${meals()}/n1/place`]: answerWeek,
    })
    await openMeal(app, 'm1')

    inPanel('[data-dinner-remove]').click()

    await vi.waitFor(() => expect(listMealTitles(app, thursday)).toEqual(['Soda bread']))
    expect(panel()).toBeNull()
    await vi.waitFor(() => expect(document.activeElement).toBe(findDay(app, thursday).querySelector('[data-plan-add]')))
    await pressUndo()
    await vi.waitFor(async () => expect(await readSentBodies(app, 'PUT', `${meals()}/n1/place`)).toEqual([{ day: thursday, position: 0 }]))
    expect(added).toEqual({ day: thursday, kind: 'Recipe', recipeId: soupId, scale: makeFraction(2), eaterIds: [sam.id], note: 'Mild' })
  })

  it('offers no Undo for removing a cooked meal, which would come back without its cook', async () => {
    world.meals = [makeMeal('m1', tuesday, { outcome: { kind: 'Cooked', verdicts: [] } })]
    const app = await openPlan(world, {
      ...facts(),
      [`DELETE ${meals()}/m1`]: () => {
        world.meals = []
        return answerWeek()
      },
    })
    await openMeal(app, 'm1')

    inPanel('[data-dinner-remove]').click()

    await expectToast('Lentil soup is removed.')
    expect([...document.querySelectorAll('[role="region"] li button')].map((button) => button.textContent!.trim())).not.toContain('Undo')
  })

  it('reads the recipe and the pantry again when the panel is opened again', async () => {
    const app = await openPlan(world, facts())
    await openMeal(app, 'm1')
    await vi.waitFor(() => expect(findRequests(app, 'GET', `${base}/pantry/recipes/${soupId}`)).toHaveLength(1))
    ;[...findDialog()!.querySelectorAll('button')].find((button) => button.getAttribute('aria-label') === 'Close')!.click()
    await vi.waitFor(() => expect(panel()).toBeNull())

    await openMeal(app, 'm1')

    await vi.waitFor(() => expect(findRequests(app, 'GET', `${base}/pantry/recipes/${soupId}`)).toHaveLength(2))
  })

  it('moves a meal to another place within its day', async () => {
    world.meals = [makeMeal('m1', thursday), makeMeal('m2', thursday, { position: 1, recipeId: breadId, title: 'Soda bread' })]
    let sent: unknown
    const app = await openPlan(world, {
      ...facts(),
      [`PUT ${meals()}/m2/place`]: async (request) => {
        sent = await request.json()
        world.meals = [makeMeal('m2', thursday, { recipeId: breadId, title: 'Soda bread' }), makeMeal('m1', thursday, { position: 1 })]
        return answerWeek()
      },
    })
    await openMeal(app, 'm2')

    inPanel('[data-dinner-move]').click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-plan-move-form]')).not.toBeNull())
    const select = document.body.querySelector<HTMLSelectElement>('[data-plan-move-position] select')!
    select.value = select.options[0]!.value
    select.dispatchEvent(new Event('change', { bubbles: true }))
    press(document.body.querySelector('[data-plan-move-confirm]')!)

    await vi.waitFor(() => expect(listMealTitles(app, thursday)).toEqual(['Soda bread', 'Lentil soup']))
    expect(sent).toEqual({ day: thursday, position: 0 })
  })

  it('has no amount, To buy, Start cooking or Plan leftovers for leftovers, and only Remove for a deleted recipe', async () => {
    world.meals = [makeMeal('m1', thursday, { kind: 'Leftovers', leftoversOf: 'm0', sourceDay: tuesday }), makeMeal('m2', friday, { recipeGone: true })]
    const app = await openPlan(world, facts())
    const has = (selector: string) => findDialog()!.querySelector(selector) !== null

    await openMeal(app, 'm1')
    expect(['[data-scale-value]', '[data-dinner-to-buy]', '[data-dinner-cook]', '[data-dinner-leftovers]'].filter(has)).toEqual([])
    expect(has('[data-dinner-see]')).toBe(true)

    findMealButton(app, 'm2').click()
    await vi.waitFor(() => expect(readText(findDialog())).toContain('This recipe was deleted.'))
    expect(['[data-dinner-see]', '[data-dinner-move]', '[data-dinner-eater]', '[data-scale-value]', 'textarea'].filter(has)).toEqual([])
    expect(has('[data-dinner-remove]')).toBe(true)
  })

  it('has no To buy for a past day or when the pantry holds nothing', async () => {
    world.meals = [makeMeal('m1', tuesday), makeMeal('m2', thursday)]
    const app = await openPlan(world, {
      [`GET ${base}/recipes/${soupId}`]: () => Response.json(recipe),
      [`GET ${base}/pantry/recipes/${soupId}`]: () => Response.json({ ...fit, stocked: false, lines: [] }),
    })

    await openMeal(app, 'm2')
    await vi.waitFor(() => expect(readText(findDialog())).toContain('4 servings'))
    expect(findDialog()!.querySelector('[data-dinner-to-buy]')).toBeNull()
    findMealButton(app, 'm1').click()
    await vi.waitFor(() => expect(readText(findDialog())).toContain('Tuesday 15'))
    expect(findDialog()!.querySelector('[data-dinner-to-buy]')).toBeNull()
  })

  it('opens to read while offline, with what changes the plan off', async () => {
    const app = await openPlan(world, facts())
    await vi.waitFor(() => expect(findMealButton(app, 'm1')).not.toBeNull())
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await openMeal(app, 'm1')

    for (const selector of ['[data-dinner-move]', '[data-dinner-remove]', '[data-dinner-leftovers]', `[data-dinner-eater]`, 'button[aria-label="Cook more"]'])
      expect(inPanel(selector).disabled, selector).toBe(true)
    expect(inPanel<HTMLAnchorElement>('[data-dinner-see]').getAttribute('href')).toBe(`/recipes/${soupId}`)
    expect(inPanel('[data-dinner-cook]')).not.toBeNull()
  })
})
