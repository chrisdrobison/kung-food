import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { makeProblemResponse } from '@/test/authFakes'
import { base, buildWeekPath, findDay, findMeal, friday, listMealTitles, makeMeal, makeWeekPlan, makeWorld, monday, openMealPanel, openPlan, pressUndo, readSentBodies, robin, sam, thursday, tuesday, type PlanApp, type PlanWorld, wednesday } from '@/test/planFakes'
import { findDialog, findRequests, readText } from '@/test/queries'
import { expectToast } from '@/test/toasts'

const meals = `${buildWeekPath(monday)}/meals`
const noRecipe = { recipeId: null, title: null }
const makePizza = (id: string, day: string, over: Partial<PlannedMealDetail> = {}) => makeMeal(id, day, { kind: 'Custom', recipeId: null, title: 'Frozen pizza', ...over })
const makeLeftovers = (id: string, day: string, over: Partial<PlannedMealDetail> = {}) => makeMeal(id, day, { kind: 'Leftovers', ...noRecipe, ...over })

let world: PlanWorld

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  world = makeWorld()
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

/** Answers an add with the week holding `made`. */
const answerAdd = (made: PlannedMealDetail) => ({
  [`POST ${meals}`]: () => {
    world.meals = [...world.meals, made]
    return Response.json(makeWeekPlan(world.meals))
  },
})

const listDialogs = () => [...document.body.querySelectorAll<HTMLElement>('[role="dialog"]')]
const findCustomForm = () => document.body.querySelector<HTMLFormElement>('[data-plan-custom-form]')
const findCustomDialog = () => findCustomForm()!.closest<HTMLElement>('[role="dialog"]')!
const findTitleField = () => findCustomForm()!.querySelector<HTMLInputElement>('input[name="title"]')!
const findCancel = () => [...findCustomDialog().querySelectorAll('button')].find((button) => readText(button) === 'Cancel')!
const typeSearch = (app: PlanApp, words: string) => app.type(findDialog()!.querySelector<HTMLInputElement>('input[type="search"]')!, words)
const pressPlanIt = () => findCustomDialog().querySelector<HTMLButtonElement>('[data-plan-custom-confirm]')!.click()

async function openAdd(app: PlanApp, date: string) {
  findDay(app, date).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
  await vi.waitFor(() => expect(findDialog()?.querySelector('[data-plan-add-custom]')).toBeTruthy())
}

async function openCustom(app: PlanApp, date: string) {
  await openAdd(app, date)
  findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-custom]')!.click()
  await vi.waitFor(() => expect(findCustomForm()).not.toBeNull())
}

describe('Leftovers in Add a meal', () => {
  it('plans leftovers on the day at once, on a day before any recipe meal, with an Undo', async () => {
    world.meals = [makeMeal('m1', friday)]
    const app = await openPlan(world, {
      ...answerAdd(makeLeftovers('l1', monday)),
      [`DELETE ${meals}/l1`]: () => {
        world.meals = world.meals.filter((meal) => meal.id !== 'l1')
        return Response.json(makeWeekPlan(world.meals))
      },
    })
    await openAdd(app, monday)

    const button = findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-leftovers]')!
    expect(button.disabled).toBe(false)
    button.click()

    await vi.waitFor(() => expect(listMealTitles(app, monday)).toEqual(['Leftovers']))
    expect(await readSentBodies(app, 'POST', meals)).toEqual([{ day: monday, kind: 'Leftovers' }])
    await expectToast('Leftovers is planned for Monday 14.')
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    await pressUndo()

    await vi.waitFor(() => expect(listMealTitles(app, monday)).toEqual([]))
  })

  it('says behind one button what these are and where leftovers of a recipe are planned', async () => {
    const app = await openPlan(world)
    await openAdd(app, friday)

    findDialog()!.querySelector<HTMLButtonElement>('[aria-label="About these"]')!.click()

    await vi.waitFor(() =>
      expect([...document.querySelectorAll('[data-info-content] p')].map(readText)).toEqual([
        'These add nothing to the shopping list and have no allergy warnings.',
        'For leftovers of a planned recipe, open that meal and choose Plan leftovers.',
      ]),
    )
    app.unmount()
  })
})

describe('Something else', () => {
  it('asks what it is with the field focused, plans it and closes, with an Undo that removes it', async () => {
    const app = await openPlan(world, {
      ...answerAdd(makePizza('c1', friday)),
      [`DELETE ${meals}/c1`]: () => {
        world.meals = []
        return Response.json(makeWeekPlan(world.meals))
      },
    })
    await openCustom(app, friday)
    expect(readText(findCustomDialog().querySelector('h2'))).toBe('Something else on Friday 18 December')
    expect(findTitleField().value).toBe('')
    await vi.waitFor(() => expect(document.activeElement).toBe(findTitleField()))

    app.type(findTitleField(), '  Frozen pizza  ')
    pressPlanIt()

    await vi.waitFor(() => expect(listMealTitles(app, friday)).toEqual(['Frozen pizza']))
    expect(await readSentBodies(app, 'POST', meals)).toEqual([{ day: friday, kind: 'Custom', title: 'Frozen pizza' }])
    await expectToast('Frozen pizza is planned for Friday 18.')
    await vi.waitFor(() => expect(listDialogs()).toHaveLength(0))
    await vi.waitFor(() => expect(document.activeElement).toBe(findDay(app, friday).querySelector('[data-plan-add]')))

    await pressUndo()

    await vi.waitFor(() => expect(listMealTitles(app, friday)).toEqual([]))
  })

  it('starts with the searched words when no recipe matches them', async () => {
    const app = await openPlan(world, {
      [`GET ${base}/recipes`]: (request) => Response.json(new URL(request.url).searchParams.has('q') ? [] : world.recipes),
    })
    await openAdd(app, friday)
    typeSearch(app, 'Frozen pizza')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-add-empty]')).not.toBeNull())

    findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-custom]')!.click()

    await vi.waitFor(() => expect(findCustomForm()).not.toBeNull())
    expect(findTitleField().value).toBe('Frozen pizza')
  })

  it('starts with all that is typed, also before the search has answered', async () => {
    const app = await openPlan(world, {
      [`GET ${base}/recipes`]: (request) => (new URL(request.url).searchParams.has('q') ? new Promise<Response>(() => {}) : Response.json(world.recipes)),
    })
    await openAdd(app, friday)
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-add-result]')).not.toBeNull())
    typeSearch(app, 'Frozen pizza')

    findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-custom]')!.click()

    await vi.waitFor(() => expect(findCustomForm()).not.toBeNull())
    expect(findTitleField().value).toBe('Frozen pizza')
  })

  it('starts with what is typed while the rows still answer an earlier search', async () => {
    const app = await openPlan(world, {
      [`GET ${base}/recipes`]: (request) => {
        const asked = new URL(request.url).searchParams.get('q')
        return asked === 'Frozen pizza' ? new Promise<Response>(() => {}) : Response.json(asked ? world.recipes.slice(0, 1) : world.recipes)
      },
    })
    await openAdd(app, friday)
    typeSearch(app, 'soup')
    await vi.waitFor(() => expect(findDialog()!.querySelectorAll('[data-plan-add-result]')).toHaveLength(1))
    typeSearch(app, 'Frozen pizza')
    await vi.waitFor(() => expect(findRequests(app, 'GET', `${base}/recipes`).some((request) => new URL(request.url).searchParams.get('q') === 'Frozen pizza')).toBe(true))

    findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-custom]')!.click()

    await vi.waitFor(() => expect(findCustomForm()).not.toBeNull())
    expect(findTitleField().value).toBe('Frozen pizza')
  })

  it('starts with the searched words when the chosen chip hides every recipe they match', async () => {
    const app = await openPlan(world)
    await openAdd(app, friday)
    const quick = await vi.waitFor(() => {
      const found = [...findDialog()!.querySelectorAll<HTMLButtonElement>('button')].find((button) => readText(button) === '30 min or less')
      expect(found).toBeDefined()
      return found!
    })
    quick.click()
    typeSearch(app, 'bread')
    await vi.waitFor(() => expect(findRequests(app, 'GET', `${base}/recipes`).some((request) => request.url.includes('q=bread'))).toBe(true))
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-add-result]')).toBeNull())
    await new Promise((resolve) => setTimeout(resolve, 50))

    findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-custom]')!.click()

    await vi.waitFor(() => expect(findCustomForm()).not.toBeNull())
    expect(findTitleField().value).toBe('bread')
  })

  it('goes back to Add a meal on Cancel, and starts afresh when opened again', async () => {
    const app = await openPlan(world)
    await openCustom(app, friday)
    app.type(findTitleField(), 'Frozen pizza')

    findCancel().click()

    await vi.waitFor(() => expect(findCustomForm()).toBeNull())
    expect(listDialogs()).toHaveLength(1)
    findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-custom]')!.click()
    await vi.waitFor(() => expect(findCustomForm()).not.toBeNull())
    expect(findTitleField().value).toBe('')
  })

  it('takes a name of exactly 100 characters', async () => {
    const title = 'x'.repeat(100)
    const app = await openPlan(world, answerAdd(makePizza('c1', friday, { title })))
    await openCustom(app, friday)

    app.type(findTitleField(), title)
    pressPlanIt()

    await vi.waitFor(async () => expect(await readSentBodies(app, 'POST', meals)).toEqual([{ day: friday, kind: 'Custom', title }]))
  })

  it('starts empty when the search matches a recipe', async () => {
    const app = await openPlan(world, {
      [`GET ${base}/recipes`]: (request) => Response.json(new URL(request.url).searchParams.has('q') ? world.recipes.slice(0, 1) : world.recipes),
    })
    await openAdd(app, friday)
    typeSearch(app, 'soup')
    await vi.waitFor(() => expect(findDialog()!.querySelectorAll('[data-plan-add-result]')).toHaveLength(1))

    findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-custom]')!.click()

    await vi.waitFor(() => expect(findCustomForm()).not.toBeNull())
    expect(findTitleField().value).toBe('')
  })

  it.each([
    ['   ', 'Type what it is.'],
    ['x'.repeat(101), 'Keep it to 100 characters.'],
  ])('adds nothing for %j and says why', async (typed, reason) => {
    const app = await openPlan(world)
    await openCustom(app, friday)

    app.type(findTitleField(), typed)
    pressPlanIt()

    await vi.waitFor(() => expect(readText(findCustomDialog())).toContain(reason))
    expect(findRequests(app, 'POST', meals)).toHaveLength(0)
  })

  it('counts spaces inside the name once, as the server keeps them', async () => {
    const app = await openPlan(world, answerAdd(makePizza('c1', friday)))
    await openCustom(app, friday)

    app.type(findTitleField(), `Frozen${' '.repeat(100)}pizza`)
    pressPlanIt()

    await vi.waitFor(async () => expect(await readSentBodies(app, 'POST', meals)).toEqual([{ day: friday, kind: 'Custom', title: 'Frozen pizza' }]))
  })

  it('can be cancelled while it is being planned, and Add a meal closes once the meal is kept', async () => {
    let answer: (response: Response) => void = () => {}
    const app = await openPlan(world, { [`POST ${meals}`]: () => new Promise<Response>((resolve) => (answer = resolve)) })
    await openCustom(app, friday)
    app.type(findTitleField(), 'Frozen pizza')
    pressPlanIt()
    await vi.waitFor(() => expect(findRequests(app, 'POST', meals)).toHaveLength(1))

    findCancel().click()
    await vi.waitFor(() => expect(findCustomForm()).toBeNull())
    expect(findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-leftovers]')!.disabled).toBe(true)

    world.meals = [makePizza('c1', friday)]
    answer(Response.json(makeWeekPlan(world.meals)))
    await vi.waitFor(() => expect(listMealTitles(app, friday)).toEqual(['Frozen pizza']))
    await vi.waitFor(() => expect(listDialogs()).toHaveLength(0))
  })

  it('stays open with what was typed and says why when the server refuses', async () => {
    const app = await openPlan(world, { [`POST ${meals}`]: () => makeProblemResponse(409, 'plan-day-full', 'A day holds at most 12 meals.') })
    await openCustom(app, friday)

    app.type(findTitleField(), 'Frozen pizza')
    pressPlanIt()

    await expectToast('A day holds at most 12 meals.')
    expect(findTitleField().value).toBe('Frozen pizza')
  })
})

describe('a meal of one’s own and leftovers that name no meal', () => {
  it('show an icon, their note and who eats, and neither a picture nor a recipe', async () => {
    world.meals = [makePizza('c1', tuesday, { note: 'Two of them', everyone: false, eaterIds: [robin.id] }), makeLeftovers('l1', wednesday, { note: 'From Sunday' })]
    const app = await openPlan(world)

    for (const [id, name, note] of [
      ['c1', 'Frozen pizza', 'Two of them'],
      ['l1', 'Leftovers', 'From Sunday'],
    ] as const) {
      const row = findMeal(app, id)
      expect(readText(row.querySelector('[data-planned-title]'))).toBe(name)
      expect(readText(row.querySelector('[data-planned-note]'))).toBe(note)
      expect(row.querySelectorAll('[data-planned-note]')).toHaveLength(1)
      expect(row.querySelector('[data-planned-icon]')).not.toBeNull()
      expect(row.querySelector('[data-planned-photo], [data-planned-photo-empty]')).toBeNull()
    }
    expect(readText(findMeal(app, 'c1').querySelector('[data-planned-eaters]'))).toBe('Eating: Robin')

    await openMealPanel(findMeal(app, 'c1'))
    expect(findDialog()!.querySelector('[data-dinner-see], [data-dinner-cook], [data-dinner-leftovers], [data-panel-picture]')).toBeNull()
    expect(findDialog()!.querySelector('[data-dinner-move]')).not.toBeNull()
  })

  it.each([
    ['Custom', makePizza, { day: thursday, kind: 'Custom', title: 'Frozen pizza', note: 'Two of them', eaterIds: [robin.id] }],
    ['unlinked leftovers', makeLeftovers, { day: thursday, kind: 'Leftovers', note: 'Two of them', eaterIds: [robin.id] }],
  ] as const)('come back with their words, eaters and place when a removal of %s is undone', async (_, make, sent) => {
    const before = makeMeal('m1', thursday, { position: 1 })
    const kept = make('o1', thursday, { note: 'Two of them', everyone: false, eaterIds: [robin.id] })
    world.meals = [kept, before]
    const app = await openPlan(world, {
      [`DELETE ${meals}/o1`]: () => {
        world.meals = [{ ...before, position: 0 }]
        return Response.json(makeWeekPlan(world.meals))
      },
      [`POST ${meals}`]: () => {
        world.meals = [...world.meals, { ...kept, id: 'o2', position: 1, eaterIds: [robin.id, sam.id] }]
        return Response.json(makeWeekPlan(world.meals))
      },
      [`PUT ${meals}/o2/place`]: () => Response.json(makeWeekPlan(world.meals)),
    })

    await openMealPanel(findMeal(app, 'o1'))
    findDialog()!.querySelector<HTMLButtonElement>('[data-dinner-remove]')!.click()
    await pressUndo()

    await vi.waitFor(async () => expect(await readSentBodies(app, 'PUT', `${meals}/o2/place`)).toEqual([{ day: thursday, position: 0 }]))
    expect(await readSentBodies(app, 'POST', meals)).toEqual([sent])
  })
})
