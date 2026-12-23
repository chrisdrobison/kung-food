import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ProposedDayDetail, ProposedRecipeDetail, WeekProposalDetail, WeekProposalRequest } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { makeProblemResponse } from '@/test/authFakes'
import { base, buildWeekPath, friday, listMealTitles, makeMeal, makeWeekPlan, makeWorld, monday, openPlan, pressUndo, readSentBodies, sam, thursday, wednesday, type Answers, type PlanApp, type PlanWorld } from '@/test/planFakes'
import { findDialog, findRequests, readText } from '@/test/queries'
import { soupId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'

const proposal = () => `${buildWeekPath(monday)}/proposal`
const accepted = () => `${proposal()}/accepted`
const ada = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Ada' }
const dalId = '66666666-0000-4000-8000-000000000001'
const breadId = '66666666-0000-4000-8000-000000000002'
const stewId = '66666666-0000-4000-8000-000000000003'
const pieId = '66666666-0000-4000-8000-000000000004'
const riceId = '66666666-0000-4000-8000-000000000005'
const saturday = '2026-12-19'

const makeDish = (recipeId: string, title: string, reasons: string[] = ['Never cooked']): ProposedRecipeDetail => ({ recipeId, title, reasons })
const makeNight = (day: string, over: Partial<ProposedDayDetail> = {}): ProposedDayDetail => ({
  day,
  pick: null,
  alternates: [],
  eaters: [sam],
  budgetMinutes: null,
  locked: false,
  scale: 1,
  leftovers: null,
  ...over,
})
const makeAnswer = (days: ProposedDayDetail[], over: Partial<WeekProposalDetail> = {}): WeekProposalDetail => ({ days, leftOut: 0, preferences: [], ...over })
const dalNight = (day: string) => makeNight(day, { pick: makeDish(dalId, 'Dal', ['Sam loved it']), alternates: [makeDish(breadId, 'Soda bread'), makeDish(stewId, 'Stew')] })

let world: PlanWorld
let eaters = [sam]

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  world = makeWorld()
  world.meals = [makeMeal('m1', friday)]
  eaters = [sam]
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

const answerWeek = () => Response.json(makeWeekPlan(world.meals, monday, eaters))
const panel = () => findDialog()?.querySelector<HTMLElement>('[data-suggest-panel]') ?? null
const find = <T extends HTMLElement = HTMLButtonElement>(selector: string) => findDialog()!.querySelector<T>(selector)!
const findAll = (selector: string) => [...findDialog()!.querySelectorAll<HTMLElement>(selector)]
const press = (selector: string) => find(selector).click()
const chip = (day: string) => find(`[data-suggest-day-chip][data-day="${day}"]`)
const listDishes = (day: string) => findAll(`[data-suggest-day][data-day="${day}"] [data-suggest-dish]`).map((dish) => dish.getAttribute('data-recipe-id'))
const wait = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms))

/** The plan with a proposal route that answers with each of the answers in turn, the last from then on, and keeps what was asked. */
async function open(answers: (WeekProposalDetail | Response)[] = [makeAnswer([dalNight(wednesday)])], extra: Answers = {}) {
  const asked: WeekProposalRequest[] = []
  const app = await openPlan(world, {
    [`GET ${buildWeekPath(monday)}`]: answerWeek,
    [`POST ${proposal()}`]: async (request) => {
      asked.push(await request.json())
      const answer = answers[Math.min(asked.length, answers.length) - 1]!
      return answer instanceof Response ? answer.clone() : Response.json(answer)
    },
    ...extra,
  })
  return { app, asked }
}

async function openSuggest(app: PlanApp) {
  const button = () => app.root.querySelector<HTMLButtonElement>('[data-plan-suggest]')!
  await vi.waitFor(() => expect(button().disabled).toBe(false))
  button().click()
  await vi.waitFor(() => expect(panel()).not.toBeNull())
}

const showDishes = () => vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-dish]')).not.toBeNull())

/** Adds the meals the picks name, as the server would, and answers with the week. */
async function answerAccept(request: Request) {
  const { picks } = (await request.json()) as { picks: { day: string; recipeId: string; leftovers?: boolean }[] }
  world.meals = [
    ...world.meals,
    ...picks.map((pick, at) => makeMeal(`n${at + world.meals.length}`, pick.day, { recipeId: pick.recipeId, kind: pick.leftovers ? 'Leftovers' : 'Recipe', title: pick.recipeId === dalId ? 'Dal' : 'Pie' })),
  ]
  return answerWeek()
}

describe('the Suggest panel', () => {
  it('asks at once for the first empty day and shows its three dishes with their reasons', async () => {
    const { app, asked } = await open()
    await openSuggest(app)
    await showDishes()

    expect(findAll('[data-suggest-day-chip]').map((c) => c.getAttribute('data-day'))).toEqual(['2026-12-16', '2026-12-17', '2026-12-18', '2026-12-19', '2026-12-20'])
    expect(findAll('[data-suggest-day-chip][aria-pressed="true"]').map((c) => c.getAttribute('data-day'))).toEqual([wednesday])
    expect(asked).toEqual([{ days: [wednesday], today: wednesday, without: [], nights: [] }])
    expect(readText(find('[data-suggest-day] h3'))).toBe('Wednesday 16')
    expect(listDishes(wednesday)).toEqual([dalId, breadId, stewId])
    expect(readText(find('[data-suggest-dish]'))).toContain('Sam loved it')
    expect(find('[data-suggest-add]').getAttribute('aria-label')).toBe('Add Dal on Wednesday 16 December')
    expect(findDialog()!.querySelector('[data-suggest-add-all]')).toBeNull()
  })

  it('shows each dish’s time and what it needs from the store', async () => {
    world.recipes = [...world.recipes, { id: dalId, title: 'Dal', createdAt: '2026-12-01T10:00:00Z', tags: [], totalMinutes: 45 }]
    world.fits = [{ recipeId: dalId, missing: ['lentils'], substituted: [], unrecognised: 0, useSoon: [] }]
    const { app } = await open()
    await openSuggest(app)
    await showDishes()

    await vi.waitFor(() => expect(readText(find('[data-suggest-dish]'))).toContain('45 min · 1 to buy'))
  })

  it('asks again when the days, the eaters or the time change, leaving out nothing', async () => {
    eaters = [sam, ada]
    const { app, asked } = await open()
    await openSuggest(app)
    await showDishes()

    chip(thursday).click()
    press(`[data-suggest-eater][data-eater-id="${ada.id}"]`)
    press('[data-suggest-time][data-minutes="45"]')

    await vi.waitFor(() => expect(asked).toHaveLength(2), { timeout: 2000 })
    await wait(500)
    expect(asked).toHaveLength(2)
    expect(asked[1]).toEqual({
      days: [wednesday, thursday],
      today: wednesday,
      without: [],
      nights: [
        { day: wednesday, eaterIds: [sam.id], budgetMinutes: 45 },
        { day: thursday, eaterIds: [sam.id], budgetMinutes: 45 },
      ],
    })
  })

  it('keeps one eater on, and asks nothing about who eats when there is one', async () => {
    const { app } = await open()
    await openSuggest(app)

    expect(findDialog()!.querySelector('[data-suggest-eater]')).toBeNull()
  })

  it('keeps the last eater on', async () => {
    eaters = [sam, ada]
    const { app } = await open()
    await openSuggest(app)

    press(`[data-suggest-eater][data-eater-id="${ada.id}"]`)
    await wait(0)
    press(`[data-suggest-eater][data-eater-id="${sam.id}"]`)
    await wait(0)

    expect(find(`[data-suggest-eater][data-eater-id="${sam.id}"]`).getAttribute('aria-pressed')).toBe('true')
  })

  it('shows only the last answer when options change while one is on its way, the old one dimmed meanwhile', async () => {
    const waiting: ((answer: Response) => void)[] = []
    const app = await openPlan(world, { [`POST ${proposal()}`]: () => new Promise<Response>((resolve) => waiting.push(resolve)) })
    await openSuggest(app)
    await vi.waitFor(() => expect(waiting).toHaveLength(1))
    waiting[0]!(Response.json(makeAnswer([dalNight(wednesday)])))
    await showDishes()

    press('[data-suggest-time][data-minutes="60"]')
    await vi.waitFor(() => expect(waiting).toHaveLength(2), { timeout: 2000 })
    expect(readText(find('[data-suggest-announcement]'))).toBe('Looking for dinners…')
    expect(find('[data-suggest-results]').getAttribute('aria-busy')).toBe('true')
    press('[data-suggest-time][data-minutes="30"]')
    await vi.waitFor(() => expect(waiting).toHaveLength(3), { timeout: 2000 })
    waiting[2]!(Response.json(makeAnswer([makeNight(wednesday, { pick: makeDish(riceId, 'Rice') })])))
    await vi.waitFor(() => expect(listDishes(wednesday)).toEqual([riceId]))
    waiting[1]!(Response.json(makeAnswer([makeNight(wednesday, { pick: makeDish(pieId, 'Pie') })])))
    await wait(20)

    expect(listDishes(wednesday)).toEqual([riceId])
    expect(find('[data-suggest-results]').getAttribute('aria-busy')).toBe('false')
  })

  it('asks for others without the dishes shown since the options last changed', async () => {
    const { app, asked } = await open([makeAnswer([dalNight(wednesday)]), makeAnswer([makeNight(wednesday, { pick: makeDish(riceId, 'Rice') })]), makeAnswer([makeNight(wednesday)])])
    await openSuggest(app)
    await showDishes()

    press('[data-suggest-others]')
    await vi.waitFor(() => expect(listDishes(wednesday)).toEqual([riceId]))
    press('[data-suggest-others]')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-nomore]')).not.toBeNull())

    expect(asked[1]!.without).toEqual([dalId, breadId, stewId])
    expect(asked[2]!.without).toEqual([dalId, breadId, stewId, riceId])
    expect(readText(find('[data-suggest-nomore]'))).toBe('There are no other recipes to suggest.')
    expect(listDishes(wednesday)).toEqual([riceId])
  })

  it('adds a dish, takes its day out of the list, and takes it back with Undo', async () => {
    const { app, asked } = await open([makeAnswer([dalNight(wednesday), makeNight(thursday, { pick: makeDish(dalId, 'Dal'), alternates: [makeDish(pieId, 'Pie')] })])], {
      [`POST ${accepted()}`]: answerAccept,
      [`DELETE ${buildWeekPath(monday)}/meals/n1`]: () => {
        world.meals = world.meals.filter((meal) => meal.id !== 'n1')
        return answerWeek()
      },
    })
    await openSuggest(app)
    await showDishes()

    press('[data-suggest-add]')

    await vi.waitFor(() => expect(findAll('[data-suggest-day]').map((day) => day.getAttribute('data-day'))).toEqual([thursday]))
    expect(await readSentBodies(app, 'POST', accepted())).toEqual([{ picks: [{ day: wednesday, recipeId: dalId, eaterIds: [sam.id] }] }])
    expect(listDishes(thursday)).toEqual([pieId])
    expect(chip(wednesday).getAttribute('aria-pressed')).toBe('false')
    await expectToast('Dal is planned for Wednesday 16.')
    await wait(500)
    expect(asked).toHaveLength(1)
    await pressUndo()
    await vi.waitFor(() => expect(listMealTitles(app, wednesday)).toEqual([]))
  })

  it('asks again for a day whose only other dish was the one added elsewhere', async () => {
    const { app, asked } = await open([makeAnswer([dalNight(wednesday), makeNight(thursday, { pick: makeDish(dalId, 'Dal') })]), makeAnswer([makeNight(thursday, { pick: makeDish(pieId, 'Pie') })])], {
      [`POST ${accepted()}`]: answerAccept,
    })
    await openSuggest(app)
    await showDishes()

    press('[data-suggest-add]')

    await vi.waitFor(() => expect(listDishes(thursday)).toEqual([pieId]))
    expect(asked[1]!.days).toEqual([thursday])
  })

  it('offers every empty day and Add all, which plans the first dish of each', async () => {
    world.meals = [makeMeal('m1', friday), makeMeal('m2', saturday)]
    const { app, asked } = await open([makeAnswer([dalNight(wednesday)]), makeAnswer([dalNight(wednesday), makeNight(thursday, { pick: makeDish(pieId, 'Pie') }), makeNight('2026-12-20', { pick: makeDish(stewId, 'Stew') })])], {
      [`POST ${accepted()}`]: answerAccept,
    })
    await openSuggest(app)
    await showDishes()

    press('[data-suggest-every]')
    await vi.waitFor(() => expect(asked).toHaveLength(2), { timeout: 2000 })
    expect(asked[1]!.days).toEqual([wednesday, thursday, '2026-12-20'])
    await vi.waitFor(() => expect(readText(find('[data-suggest-add-all]'))).toBe('Add all 3'))
    press('[data-suggest-add-all]')

    await vi.waitFor(() => expect(listMealTitles(app, thursday)).toHaveLength(1))
    expect((await readSentBodies(app, 'POST', accepted()))[0].picks.map((pick: { recipeId: string }) => pick.recipeId)).toEqual([dalId, pieId, stewId])
    expect(findAll('[data-suggest-day]')).toEqual([])
  })

  it('says a dish is cooked double and plans its leftovers with whichever dish is added', async () => {
    const answer = makeAnswer([
      makeNight(wednesday, { pick: makeDish(dalId, 'Dal'), alternates: [makeDish(breadId, 'Soda bread')], scale: 2 }),
      makeNight(thursday, { leftovers: { sourceDay: wednesday, recipeId: dalId, title: 'Dal' } }),
    ])
    const { app, asked } = await open([makeAnswer([dalNight(wednesday)]), answer], { [`POST ${accepted()}`]: answerAccept })
    await openSuggest(app)
    await showDishes()
    expect(findDialog()!.querySelector('[data-plan-suggest-leftovers]')).toBeNull()

    chip(thursday).click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-suggest-leftovers]')).not.toBeNull())
    const select = find<HTMLSelectElement>('[data-plan-suggest-leftovers] select')
    expect([...select.options].map((option) => option.textContent)).toEqual(['None', '1'])
    select.value = '1'
    select.dispatchEvent(new Event('change'))
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-double]')).not.toBeNull(), { timeout: 2000 })
    expect(asked[1]!.leftoversNights).toBe(1)
    expect(readText(find('[data-suggest-double]'))).toBe('Cook double: leftovers on Thursday 17.')
    findAll('[data-suggest-add]')[1]!.click()

    await vi.waitFor(() => expect(findAll('[data-suggest-day]')).toEqual([]))
    expect((await readSentBodies(app, 'POST', accepted()))[0].picks).toEqual([
      { day: wednesday, recipeId: breadId, eaterIds: [sam.id], scale: 2 },
      { day: thursday, recipeId: breadId, eaterIds: [sam.id], leftovers: true },
    ])
  })

  it('says to choose a day when none is on', async () => {
    const { app } = await open()
    await openSuggest(app)
    await showDishes()

    chip(wednesday).click()

    await vi.waitFor(() => expect(readText(find('[data-suggest-panel]'))).toContain('Choose a day.'))
    expect(findDialog()!.querySelector('[data-suggest-day]')).toBeNull()
  })

  it('says there is nothing to suggest, and how many recipes were left out', async () => {
    const { app } = await open([makeAnswer([makeNight(wednesday)], { leftOut: 2 })])
    await openSuggest(app)

    await vi.waitFor(() => expect(readText(find('[data-suggest-empty]'))).toBe('There is no recipe to suggest.'))
    expect(readText(find('[data-plan-suggest-left-out]'))).toBe('2 recipes were left out for foods someone does not eat.')
  })

  it('says it in the singular for one recipe left out', async () => {
    const { app } = await open([makeAnswer([dalNight(wednesday)], { leftOut: 1 })])
    await openSuggest(app)
    await showDishes()

    expect(readText(find('[data-plan-suggest-left-out]'))).toBe('1 recipe was left out for a food someone does not eat.')
  })

  it('offers the pantry choice when the pantry holds something, on Use the pantry, and sends the choice', async () => {
    const { app, asked } = await open(undefined, {
      [`GET ${base}/pantry`]: () => Response.json({ version: 1, locations: [{ id: 'l', name: 'Cupboard', stock: [{ id: 's', name: 'Rice', state: 'Have' }] }] }),
    })
    await openSuggest(app)
    await showDishes()

    expect(find<HTMLSelectElement>('[data-plan-suggest-pantry] select').value).toBe('some')
    expect(asked[0]!.pantryFirst).toBe('some')
    const select = find<HTMLSelectElement>('[data-plan-suggest-pantry] select')
    expect([...select.options].map((option) => option.textContent)).toEqual(['Shop freely', 'Use the pantry', 'Avoid the store'])
    select.value = 'off'
    select.dispatchEvent(new Event('change'))
    await vi.waitFor(() => expect(asked).toHaveLength(2), { timeout: 2000 })
    expect(asked[1]).not.toHaveProperty('pantryFirst')
    select.value = 'most'
    select.dispatchEvent(new Event('change'))
    await vi.waitFor(() => expect(asked).toHaveLength(3), { timeout: 2000 })
    await showDishes()
    await vi.waitFor(() => expect(find<HTMLButtonElement>('[data-suggest-others]').disabled).toBe(false))
    find<HTMLButtonElement>('[data-suggest-others]').click()
    await vi.waitFor(() => expect(asked).toHaveLength(4))
    expect(asked[3]!.pantryFirst).toBe('most')
  })

  it('has no pantry choice when everything in the pantry is out', async () => {
    const { app, asked } = await open(undefined, {
      [`GET ${base}/pantry`]: () => Response.json({ version: 1, locations: [{ id: 'l', name: 'Cupboard', stock: [{ id: 's', name: 'Rice', state: 'Out' }] }] }),
    })
    await openSuggest(app)
    await showDishes()

    expect(findDialog()!.querySelector('[data-plan-suggest-pantry]')).toBeNull()
    expect(asked[0]).not.toHaveProperty('pantryFirst')
  })

  it('has no pantry choice when the pantry cannot be read', async () => {
    const { app, asked } = await open()
    await openSuggest(app)
    await showDishes()

    expect(findDialog()!.querySelector('[data-plan-suggest-pantry]')).toBeNull()
    expect(asked[0]).not.toHaveProperty('pantryFirst')
  })

  it('is off with words when the week is over, and with the offline sentence while offline', async () => {
    const app = await openPlan(world, {}, { path: '/plan/2026-12-07' })
    const button = () => app.root.querySelector<HTMLButtonElement>('[data-plan-suggest]')!

    await vi.waitFor(() => expect(button()?.disabled).toBe(true))
    expect(readText(app.root.querySelector('[data-plan-suggest-reason]'))).toBe('This week is over.')
    expect(button().getAttribute('aria-describedby')).toBe('plan-suggest-note')
  })

  it('shows a refusal of the proposal, and of the add, and stays open', async () => {
    const { app } = await open([makeProblemResponse(400, 'proposal-days-invalid', 'Name at least one day.'), makeAnswer([dalNight(wednesday)])], {
      [`POST ${accepted()}`]: () => makeProblemResponse(409, 'plan-day-full', 'A day holds at most 12 meals.'),
    })
    await openSuggest(app)
    await vi.waitFor(() => expect(readToasts().join()).toContain('Name at least one day.'))
    press('[data-suggest-time][data-minutes="60"]')
    await showDishes()

    press('[data-suggest-add]')

    await vi.waitFor(() => expect(readToasts().join()).toContain('12 meals'))
    expect(listDishes(wednesday)).toEqual([dalId, breadId, stewId])
  })

  it('tells each meal refused for an allergy, with who and which food', async () => {
    const { app } = await open(undefined, {
      [`POST ${accepted()}`]: () =>
        Response.json(
          {
            type: 'urn:kungfood:problem:plan-has-allergy-conflict',
            title: 'A meal has a food someone is allergic to',
            status: 409,
            meals: [{ index: 0, day: wednesday, recipeId: soupId, title: 'Lentil soup', conflicts: [{ eaterId: 'e1', eaterName: 'Robin', food: 'peanut' }] }],
          },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })
    await openSuggest(app)
    await showDishes()

    press('[data-suggest-add]')

    await expectToast('Nothing was added.\nLentil soup on Wednesday 16 December: Robin is allergic to peanut.')
  })

  it('takes the place of the dinner panel, one panel at a time', async () => {
    const { app } = await open()
    app.root.querySelector<HTMLButtonElement>('[data-meal-button]')!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelector('[data-dinner-panel]')).toBeTruthy())

    app.root.querySelector<HTMLButtonElement>('[data-plan-suggest]')!.click()

    await vi.waitFor(() => expect(document.body.querySelector('[data-suggest-panel]')).not.toBeNull())
    await vi.waitFor(() => expect(document.body.querySelector('[data-dinner-panel]')).toBeNull())
    expect(findRequests(app, 'PUT', `${buildWeekPath(monday)}/meals/m1`)).toHaveLength(0)
  })
})
