import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail, ProposalPreferenceDetail, ProposedRecipeDetail, WeekPlanDetail, WeekProposalDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soupId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const weekPath = `${base}/week-plans/2026-12-14`
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const wednesday = '2026-12-16'
const thursday = '2026-12-17'
const friday = '2026-12-18'
const dalId = '66666666-0000-4000-8000-000000000001'
const breadId = '66666666-0000-4000-8000-000000000002'
const stewId = '66666666-0000-4000-8000-000000000003'
const pieId = '66666666-0000-4000-8000-000000000004'

const makePlanned = (id: string, day: string): PlannedMealDetail => ({
  id,
  day,
  position: 0,
  kind: 'Recipe',
  recipeGone: false,
  scale: { numerator: 1, denominator: 1 },
  eaterIds: [sam.id],
  everyone: true,
  foodConflicts: [],
  outcome: { kind: 'None' },
  recipeId: soupId,
  title: 'Lentil soup',
})
const makeWeekPlan = (meals: PlannedMealDetail[]): WeekPlanDetail => ({ week: '2026-12-14', eaters: [sam], meals, addedToShoppingAt: null })
const makeRecipe = (recipeId: string, title: string, reasons: string[] = ['Never cooked']): ProposedRecipeDetail => ({ recipeId, title, reasons })

let current: WeekPlanDetail
type Answers = Record<string, (request: Request) => Response | Promise<Response>>
async function open(extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  return mountRoutedApp(
    '/plan',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${weekPath}`]: () => Response.json(current),
      ...extra,
    },
    true,
  )
}

const button = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector<HTMLButtonElement>('[data-plan-suggest]')!
const hook = (name: string) => findDialog()!.querySelector<HTMLButtonElement>(`[data-plan-${name}]`)!
const findHooks = (name: string) => [...findDialog()!.querySelectorAll<HTMLElement>(`[data-plan-${name}]`)]
const dayBox = (day: string) => findDialog()!.querySelector<HTMLElement>(`[data-plan-suggest-day][data-day="${day}"] [role="checkbox"]`)!
const ticks = () => findHooks('suggest-day').map((row) => row.querySelector('[role="checkbox"]')!.getAttribute('aria-checked') === 'true')
const proposedDay = (day: string) => findDialog()!.querySelector<HTMLElement>(`[data-plan-proposed-day][data-day="${day}"]`)!

async function openDialog(app: Awaited<ReturnType<typeof open>>) {
  await vi.waitFor(() => expect(button(app).disabled).toBe(false))
  button(app).click()
  await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-suggest-dialog]')).not.toBeNull())
}

async function suggest(app: Awaited<ReturnType<typeof open>>) {
  await openDialog(app)
  hook('suggest-go').click()
  await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull())
}

const makeProposal = (): WeekProposalDetail => ({
  days: [
    { day: wednesday, pick: makeRecipe(dalId, 'Dal', ['Ada and Sam loved it', 'Not cooked for 6 weeks']), alternates: [makeRecipe(breadId, 'Soda bread'), makeRecipe(stewId, 'Stew')], eaters: [sam], budgetMinutes: null, locked: false, scale: 1, leftovers: null },
    { day: thursday, pick: makeRecipe(pieId, 'Pie'), alternates: [], eaters: [sam], budgetMinutes: null, locked: false, scale: 1, leftovers: null },
  ],
  leftOut: 0,
  preferences: [],
})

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

describe('suggesting meals for the week', () => {
  it('lists the days from today on, ticks the empty ones and leaves a day with a meal unticked', async () => {
    current = makeWeekPlan([makePlanned('m1', friday)])
    const app = await open()
    await openDialog(app)

    expect(findHooks('suggest-day').map((row) => row.getAttribute('data-day'))).toEqual(['2026-12-16', '2026-12-17', '2026-12-18', '2026-12-19', '2026-12-20'])
    expect(ticks()).toEqual([true, true, false, true, true])
    expect(readText(findHooks('suggest-day')[2])).toContain('1 meal planned')
  })

  it('is off with the offline sentence as its reason while offline', async () => {
    current = makeWeekPlan([])
    const app = await open()
    await vi.waitFor(() => expect(button(app).disabled).toBe(false))
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))
    await vi.waitFor(() => expect(button(app).disabled).toBe(true))
    expect(app.root.querySelector('[data-plan-suggest-reason]')).toBeNull()
    expect(readText(app.root.querySelector('[data-plan-offline]'))).toBe('Offline: this is the week as last read, and changing it needs a connection.')
    expect(button(app).getAttribute('aria-describedby')).toBe('plan-offline-note')
  })

  it('is off with words when the week is over', async () => {
    vi.setSystemTime(new Date(2026, 11, 22, 10, 0))
    current = makeWeekPlan([])
    const app = await open({
      [`GET ${base}/week-plans/2026-12-14`]: () => Response.json(current),
      [`GET ${base}/week-plans/2026-12-07`]: () => Response.json({ ...current, week: '2026-12-07' }),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-week]')).not.toBeNull())
    app.root.querySelector<HTMLButtonElement>('[data-plan-prev]')!.click()
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-suggest]')).not.toBeNull())
    expect(button(app).disabled).toBe(true)
    expect(readText(app.root.querySelector('[data-plan-suggest-reason]'))).toContain('This week is over')
  })

  it('sends the ticked days with today and shows each pick with its reasons and its alternates', async () => {
    current = makeWeekPlan([makePlanned('m1', friday)])
    let sent: unknown = null
    const app = await open({
      [`POST ${weekPath}/proposal`]: async (request) => {
        sent = await request.json()
        return Response.json(makeProposal())
      },
    })
    await openDialog(app)

    dayBox(thursday).click()
    await vi.waitFor(() => expect(ticks()).toEqual([true, false, false, true, true]))
    hook('suggest-go').click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull())

    expect(sent).toEqual({ days: [wednesday, '2026-12-19', '2026-12-20'], today: wednesday, without: [], nights: [] })
    const day = proposedDay(wednesday)
    expect(day.querySelector('[data-plan-proposed-pick]')!.getAttribute('data-recipe-id')).toBe(dalId)
    expect(readText(day.querySelector('[data-plan-proposed-pick] a'))).toBe('Dal')
    expect(day.querySelector('[data-plan-proposed-pick] a')!.getAttribute('href')).toBe(`/recipes/${dalId}`)
    expect([...day.querySelectorAll('[data-plan-proposed-reason]')].map(readText)).toEqual(['Ada and Sam loved it', 'Not cooked for 6 weeks'])
    expect([...day.querySelectorAll('[data-plan-proposed-alternate]')].map((row) => row.getAttribute('data-recipe-id'))).toEqual([breadId, stewId])
  })

  it('names the recipe and the day on every control that uses an alternate or leaves a day out', async () => {
    current = makeWeekPlan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json(makeProposal()) })
    await suggest(app)

    const labels = findHooks('proposed-use').map((control) => control.getAttribute('aria-label'))
    expect(labels).toEqual(['Use Soda bread on Wednesday 16 December', 'Use Stew on Wednesday 16 December'])
    expect(findHooks('proposed-drop').map((control) => control.getAttribute('aria-label'))).toEqual([
      'Leave out Dal on Wednesday 16 December',
      'Leave out Pie on Thursday 17 December',
    ])
  })

  it('swaps an alternate with the days pick', async () => {
    current = makeWeekPlan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json(makeProposal()) })
    await suggest(app)

    proposedDay(wednesday).querySelectorAll<HTMLButtonElement>('[data-plan-proposed-use]')[0]!.click()

    await vi.waitFor(() => expect(proposedDay(wednesday).querySelector('[data-plan-proposed-pick]')!.getAttribute('data-recipe-id')).toBe(breadId))
    expect([...proposedDay(wednesday).querySelectorAll('[data-plan-proposed-alternate]')].map((row) => row.getAttribute('data-recipe-id'))).toEqual([dalId, stewId])
  })

  it('drops a day and adds only the rest, sending the picks as they stand', async () => {
    current = makeWeekPlan([])
    let sent: unknown = null
    const added = makeWeekPlan([{ ...makePlanned('n1', wednesday), recipeId: breadId, title: 'Soda bread' }])
    const app = await open({
      [`POST ${weekPath}/proposal`]: () => Response.json(makeProposal()),
      [`POST ${weekPath}/proposal/accepted`]: async (request) => {
        sent = await request.json()
        return Response.json(added)
      },
    })
    await suggest(app)

    proposedDay(wednesday).querySelectorAll<HTMLButtonElement>('[data-plan-proposed-use]')[0]!.click()
    await vi.waitFor(() => expect(proposedDay(wednesday).querySelector('[data-plan-proposed-pick]')!.getAttribute('data-recipe-id')).toBe(breadId))
    proposedDay(thursday).querySelector<HTMLButtonElement>('[data-plan-proposed-drop]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector(`[data-plan-proposed-day][data-day="${thursday}"]`)).toBeNull())
    hook('suggest-accept').click()

    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).toBeNull())
    expect(sent).toEqual({ picks: [{ day: wednesday, recipeId: breadId, eaterIds: [sam.id] }] })
    await vi.waitFor(() => expect(app.root.textContent).toContain('Soda bread'))
  })

  it('asks for others leaving out every recipe shown so far, picks and alternates', async () => {
    current = makeWeekPlan([])
    const sent: unknown[] = []
    const app = await open({
      [`POST ${weekPath}/proposal`]: async (request) => {
        sent.push(await request.json())
        return Response.json(sent.length === 1 ? makeProposal() : { days: [{ day: wednesday, pick: makeRecipe('77777777-0000-4000-8000-000000000001', 'Rice'), alternates: [], eaters: [sam], budgetMinutes: null }] })
      },
    })
    await suggest(app)

    hook('suggest-others').click()
    await vi.waitFor(() => expect(proposedDay(wednesday).querySelector('[data-plan-proposed-pick] a')!.textContent).toBe('Rice'))
    expect((sent[1] as { without: string[]; days: string[] }).without).toEqual([dalId, breadId, stewId, pieId])
    expect((sent[1] as { days: string[] }).days).toEqual([wednesday, thursday])
  })

  it('shows each preference of the answer as met or not met and sends them back when asking for others', async () => {
    current = makeWeekPlan([])
    const makeWish = (kind: ProposalPreferenceDetail['kind'], extra: Partial<ProposalPreferenceDetail>): ProposalPreferenceDetail => ({
      kind,
      meal: null,
      min: null,
      max: null,
      day: null,
      foodId: null,
      foodName: null,
      met: true,
      found: null,
      ...extra,
    })
    const preferences = [
      makeWish('nights', { meal: { tag: 'Soup' }, min: 1, found: 1 }),
      makeWish('day', { meal: { group: 'Seafood' }, day: thursday, met: false }),
      makeWish('use-food', { foodId: 'spinach', foodName: 'Spinach' }),
      makeWish('avoid-food', { foodId: 'mushroom', foodName: 'Mushroom' }),
    ]
    const sent: unknown[] = []
    const app = await open({
      [`POST ${weekPath}/proposal`]: async (request) => {
        sent.push(await request.json())
        const answer = makeProposal()
        answer.days[0]!.pick = makeRecipe(dalId, 'Dal', ['You asked for soup', 'Not cooked for 6 weeks'])
        return Response.json({ ...answer, preferences })
      },
    })
    await suggest(app)

    const rows = findHooks('preference')
    expect(rows.map(readText)).toEqual(['One soup night, met', 'Seafood on Thursday, not met', 'Use spinach, met', 'No mushroom, met'])
    expect(rows.map((row) => row.getAttribute('data-met'))).toEqual(['true', 'false', 'true', 'true'])
    expect([...proposedDay(wednesday).querySelectorAll('[data-plan-proposed-reason]')].map(readText)[0]).toBe('You asked for soup')

    hook('suggest-others').click()
    await vi.waitFor(() => expect(sent).toHaveLength(2))
    expect(sent[0]).not.toHaveProperty('preferences')
    expect((sent[1] as { preferences: unknown }).preferences).toEqual([
      { kind: 'nights', meal: { tag: 'Soup' }, min: 1 },
      { kind: 'day', meal: { group: 'Seafood' }, day: thursday },
      { kind: 'use-food', foodId: 'spinach' },
      { kind: 'avoid-food', foodId: 'mushroom' },
    ])
  })

  it('says so when no recipe can be suggested', async () => {
    current = makeWeekPlan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json({ days: [{ day: wednesday, pick: null, alternates: [], eaters: [sam], budgetMinutes: null }] }) })
    await openDialog(app)

    hook('suggest-go').click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-suggest-empty]')).not.toBeNull())
    expect(findDialog()!.querySelector('[data-plan-proposed-day]')).toBeNull()
  })

  it('says how many recipes were left out because someone does not eat an ingredient, and nothing when none were', async () => {
    current = makeWeekPlan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json({ ...makeProposal(), leftOut: 3 }) })
    await suggest(app)

    const line = findDialog()!.querySelector('[data-plan-suggest-left-out]')!
    expect(readText(line)).toBe('3 recipes were left out for foods someone does not eat.')
    expect(line.getAttribute('data-count')).toBe('3')
  })

  it('says it in the singular for one recipe', async () => {
    current = makeWeekPlan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json({ ...makeProposal(), leftOut: 1 }) })
    await suggest(app)

    expect(readText(findDialog()!.querySelector('[data-plan-suggest-left-out]'))).toBe('1 recipe was left out for a food someone does not eat.')
  })

  it('has no left-out line when none were left out', async () => {
    current = makeWeekPlan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json(makeProposal()) })
    await suggest(app)

    expect(findDialog()!.querySelector('[data-plan-suggest-left-out]')).toBeNull()
  })

  it('explains an empty answer by the recipes left out', async () => {
    current = makeWeekPlan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json({ days: [{ day: wednesday, pick: null, alternates: [], eaters: [sam], budgetMinutes: null }], leftOut: 2 }) })
    await openDialog(app)

    hook('suggest-go').click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-suggest-empty]')).not.toBeNull())

    expect(readText(findDialog()!.querySelector('[data-plan-suggest-empty]'))).toBe('There is no recipe to suggest.')
    expect(readText(findDialog()!.querySelector('[data-plan-suggest-left-out]'))).toBe('2 recipes were left out for foods someone does not eat.')
  })

  it('shows a day with no recipe left as such', async () => {
    current = makeWeekPlan([])
    const app = await open({
      [`POST ${weekPath}/proposal`]: () =>
        Response.json({ days: [{ day: wednesday, pick: makeRecipe(dalId, 'Dal'), alternates: [], eaters: [sam], budgetMinutes: null }, { day: thursday, pick: null, alternates: [], eaters: [sam], budgetMinutes: null }] }),
    })
    await suggest(app)

    expect(proposedDay(thursday).querySelector('[data-plan-proposed-none]')).not.toBeNull()
    expect(findHooks('suggest-accept')).toHaveLength(1)
  })

  it('shows a refusal of the proposal in the sheet', async () => {
    current = makeWeekPlan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => makeProblemResponse(400, 'proposal-days-invalid', 'Name at least one day.') })
    await openDialog(app)

    hook('suggest-go').click()

    await vi.waitFor(() => expect(readToasts()).toHaveLength(1))
    expect(findDialog()!.querySelector('[data-plan-proposed-day]')).toBeNull()
  })

  it('shows a refusal of the add in the sheet and keeps it open', async () => {
    current = makeWeekPlan([])
    const app = await open({
      [`POST ${weekPath}/proposal`]: () => Response.json(makeProposal()),
      [`POST ${weekPath}/proposal/accepted`]: () => makeProblemResponse(409, 'plan-day-full', 'A day holds at most 12 meals.'),
    })
    await suggest(app)

    hook('suggest-accept').click()

    await expectToast('12 meals')
    expect(findDialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull()
  })

  it('tells each meal refused for an allergy in one sentence, with who and which food, and keeps the sheet open', async () => {
    current = makeWeekPlan([])
    const app = await open({
      [`POST ${weekPath}/proposal`]: () => Response.json(makeProposal()),
      [`POST ${weekPath}/proposal/accepted`]: () =>
        Response.json(
          {
            type: 'urn:kungfood:problem:plan-has-allergy-conflict',
            title: 'A meal has a food someone is allergic to',
            status: 409,
            detail: 'Some meals have a food someone eating them is allergic to, so none was added.',
            meals: [
              { index: 0, day: wednesday, recipeId: soupId, title: 'Lentil soup', conflicts: [{ eaterId: 'e1', eaterName: 'Robin', food: 'peanut' }] },
            ],
          },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })
    await suggest(app)

    hook('suggest-accept').click()

    await expectToast('Nothing was added.\nLentil soup on Wednesday 16 December: Robin is allergic to peanut.')
    expect(findDialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull()
  })

  it('announces that it is looking and what it found', async () => {
    current = makeWeekPlan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json(makeProposal()) })
    await suggest(app)

    expect(findDialog()!.querySelector('[role="status"]')!.textContent).toBe('Showing suggested meals.')
  })
  describe('who is eating and how long the cook has, night by night', () => {
    const ada = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Ada' }
    const chip = (day: string, id: string) => findDialog()!.querySelector<HTMLButtonElement>(`[data-plan-suggest-day][data-day="${day}"] [data-eater-id="${id}"]`)!
    const limitOf = (day: string) => findDialog()!.querySelector<HTMLSelectElement>(`[data-plan-suggest-day][data-day="${day}"] [data-plan-suggest-limit] select`)!

    it('shows each ticked day with everyone eating and no time limit, and leaves a day alone that is not ticked', async () => {
      current = { ...makeWeekPlan([makePlanned('m1', friday)]), eaters: [sam, ada] }
      const app = await open()
      await openDialog(app)

      expect(chip(wednesday, sam.id).getAttribute('aria-pressed')).toBe('true')
      expect(chip(wednesday, ada.id).getAttribute('aria-pressed')).toBe('true')
      expect(limitOf(wednesday).value).toBe('')
      expect([...limitOf(wednesday).options].map((option) => option.textContent)).toEqual(['Any', '30 minutes', '45 minutes', '60 minutes'])
      expect(findDialog()!.querySelector(`[data-plan-suggest-day][data-day="${friday}"] [data-plan-suggest-night]`)).toBeNull()
    })

    it('sends the eaters and the limit of only the nights that differ from everyone with no limit', async () => {
      current = { ...makeWeekPlan([]), eaters: [sam, ada] }
      let sent: { nights: unknown } | null = null
      const app = await open({
        [`POST ${weekPath}/proposal`]: async (request) => {
          sent = await request.json()
          return Response.json(makeProposal())
        },
      })
      await openDialog(app)

      chip(wednesday, ada.id).click()
      await vi.waitFor(() => expect(chip(wednesday, ada.id).getAttribute('aria-pressed')).toBe('false'))
      limitOf(thursday).value = '45'
      limitOf(thursday).dispatchEvent(new Event('change'))
      hook('suggest-go').click()
      await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull())

      expect(sent!.nights).toEqual([
        { day: wednesday, eaterIds: [sam.id] },
        { day: thursday, budgetMinutes: 45 },
      ])
    })

    it('keeps at least one eater on a night', async () => {
      current = { ...makeWeekPlan([]), eaters: [sam, ada] }
      const app = await open()
      await openDialog(app)

      expect(findDialog()!.querySelector('[data-plan-suggest-about]')).not.toBeNull()

      chip(wednesday, ada.id).click()
      await vi.waitFor(() => expect(chip(wednesday, ada.id).getAttribute('aria-pressed')).toBe('false'))
      chip(wednesday, sam.id).click()

      await vi.waitFor(() => expect(chip(wednesday, sam.id).getAttribute('aria-pressed')).toBe('true'))
    })

    it('asks nothing about who is eating when there is one eater', async () => {
      current = makeWeekPlan([])
      const app = await open()
      await openDialog(app)

      expect(findDialog()!.querySelector('[data-plan-suggest-eaters]')).toBeNull()
      expect(findDialog()!.querySelector('[data-plan-suggest-about]')).toBeNull()
      expect(limitOf(wednesday)).not.toBeNull()
    })

    it('adds a proposed night meal for the eaters it was for', async () => {
      current = { ...makeWeekPlan([]), eaters: [sam, ada] }
      let accepted: unknown = null
      const app = await open({
        [`POST ${weekPath}/proposal`]: () =>
          Response.json({ days: [{ day: wednesday, pick: makeRecipe(dalId, 'Dal', ['Ready in 25 minutes']), alternates: [], eaters: [sam], budgetMinutes: 30 }], leftOut: 0 }),
        [`POST ${weekPath}/proposal/accepted`]: async (request) => {
          accepted = await request.json()
          return Response.json(makeWeekPlan([]))
        },
      })
      await suggest(app)

      hook('suggest-accept').click()
      await vi.waitFor(() => expect(accepted).not.toBeNull())
      expect(accepted).toEqual({ picks: [{ day: wednesday, recipeId: dalId, eaterIds: [sam.id] }] })
    })
  })

  describe('keeping picks and leftovers nights', () => {
    const keep = (day: string) => proposedDay(day).querySelector<HTMLButtonElement>('[data-plan-proposed-keep]')!
    const makeNight = (day: string, rest: object = {}) => ({ day, pick: null, alternates: [], eaters: [sam], budgetMinutes: null, locked: false, scale: 1, leftovers: null, ...rest })
    const makeLeftoversProposal = (): WeekProposalDetail => ({
      days: [
        makeNight(wednesday, { pick: makeRecipe(dalId, 'Dal'), alternates: [makeRecipe(breadId, 'Soda bread')], scale: 2 }),
        makeNight(thursday, { leftovers: { sourceDay: wednesday, recipeId: dalId, title: 'Dal' } }),
        makeNight(friday, { pick: makeRecipe(pieId, 'Pie') }),
      ],
      leftOut: 0,
      preferences: [],
    })
    const leftoversSelect = () => findDialog()!.querySelector<HTMLSelectElement>('[data-plan-suggest-leftovers] select')!

    it('offers leftovers nights only with more than one day ticked, up to one fewer than the days and at most three', async () => {
      current = makeWeekPlan([])
      const app = await open()
      await openDialog(app)

      expect([...leftoversSelect().options].map((option) => option.textContent)).toEqual(['None', '1', '2', '3'])
      for (const day of ['2026-12-18', '2026-12-19', '2026-12-20']) dayBox(day).click()
      await vi.waitFor(() => expect(ticks()).toEqual([true, true, false, false, false]))
      expect([...leftoversSelect().options].map((option) => option.textContent)).toEqual(['None', '1'])
      dayBox(thursday).click()
      await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-suggest-leftovers]')).toBeNull())
    })

    it('sends the number of leftovers nights only when one is asked for', async () => {
      current = makeWeekPlan([])
      const sent: Record<string, unknown>[] = []
      const app = await open({
        [`POST ${weekPath}/proposal`]: async (request) => {
          sent.push(await request.json())
          return Response.json(makeLeftoversProposal())
        },
      })
      await openDialog(app)

      leftoversSelect().value = '1'
      leftoversSelect().dispatchEvent(new Event('change'))
      hook('suggest-go').click()
      await vi.waitFor(() => expect(findDialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull())

      expect(sent[0]!.leftoversNights).toBe(1)
      expect('locked' in sent[0]!).toBe(false)
    })

    it('shows a leftovers night as leftovers of its meal, cook double on that meal, and adds both with the scale and the flag', async () => {
      current = makeWeekPlan([])
      let accepted: unknown = null
      const app = await open({
        [`POST ${weekPath}/proposal`]: () => Response.json(makeLeftoversProposal()),
        [`POST ${weekPath}/proposal/accepted`]: async (request) => {
          accepted = await request.json()
          return Response.json(makeWeekPlan([]))
        },
      })
      await suggest(app)

      expect([...proposedDay(thursday).querySelectorAll('[data-plan-proposed-leftovers] p')].map(readText)).toEqual(['Leftovers of Dal'])
      expect(proposedDay(thursday).querySelector('[data-plan-proposed-keep]')).toBeNull()
      expect(proposedDay(wednesday).querySelector('[data-plan-proposed-double]')).not.toBeNull()
      expect(proposedDay(thursday).querySelector('[data-plan-proposed-drop]')!.getAttribute('aria-label')).toBe('Leave out leftovers on Thursday 17 December')
      hook('suggest-accept').click()

      await vi.waitFor(() => expect(accepted).not.toBeNull())
      expect(accepted).toEqual({
        picks: [
          { day: wednesday, recipeId: dalId, eaterIds: [sam.id], scale: 2 },
          { day: thursday, recipeId: dalId, eaterIds: [sam.id], leftovers: true },
          { day: friday, recipeId: pieId, eaterIds: [sam.id] },
        ],
      })
    })

    it('leaves out the leftovers with the meal they are of and follows a swapped meal', async () => {
      current = makeWeekPlan([])
      const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json(makeLeftoversProposal()) })
      await suggest(app)

      proposedDay(wednesday).querySelector<HTMLButtonElement>('[data-plan-proposed-use]')!.click()
      await vi.waitFor(() => expect(readText(proposedDay(thursday).querySelector('[data-plan-proposed-leftovers]'))).toContain('Leftovers of Soda bread'))
      proposedDay(wednesday).querySelector<HTMLButtonElement>('[data-plan-proposed-drop]')!.click()

      await vi.waitFor(() => expect(findHooks('proposed-day').map((day) => day.getAttribute('data-day'))).toEqual([friday]))
    })

    it('sends the kept picks and the leftovers nights shown when asking for others, and keeps a kept pick pressed', async () => {
      current = makeWeekPlan([])
      const sent: Record<string, unknown>[] = []
      const app = await open({
        [`POST ${weekPath}/proposal`]: async (request) => {
          sent.push(await request.json())
          return Response.json(
            sent.length === 1
              ? makeLeftoversProposal()
              : { days: [makeNight(wednesday, { pick: makeRecipe(dalId, 'Dal'), locked: true, scale: 2 }), makeNight(thursday, { leftovers: { sourceDay: wednesday, recipeId: dalId, title: 'Dal' } }), makeNight(friday, { pick: makeRecipe(stewId, 'Stew') })] },
          )
        },
      })
      await suggest(app)

      expect(keep(wednesday).getAttribute('aria-pressed')).toBe('false')
      expect(keep(wednesday).getAttribute('aria-label')).toBe('Keep Dal on Wednesday 16 December')
      keep(wednesday).click()
      await vi.waitFor(() => expect(keep(wednesday).getAttribute('aria-pressed')).toBe('true'))
      hook('suggest-others').click()
      await vi.waitFor(() => expect(readText(proposedDay(friday).querySelector('[data-plan-proposed-pick] a'))).toBe('Stew'))

      expect(sent[1]!.locked).toEqual([{ day: wednesday, recipeId: dalId }])
      expect(sent[1]!.leftoversNights).toBe(1)
      expect(sent[1]!.days).toEqual([wednesday, thursday, friday])
      expect(keep(wednesday).getAttribute('aria-pressed')).toBe('true')
      expect(keep(friday).getAttribute('aria-pressed')).toBe('false')
    })

    it('shows the refusal of a kept pick in the sheet', async () => {
      current = makeWeekPlan([])
      let asked = 0
      const app = await open({
        [`POST ${weekPath}/proposal`]: () => (++asked === 1 ? Response.json(makeProposal()) : makeProblemResponse(409, 'locked-pick-breaks-night-rules', 'Nothing was proposed: Dal on 2026-12-16 (Robin is allergic to peanut). Ask again without the kept pick.')),
      })
      await suggest(app)

      keep(wednesday).click()
      hook('suggest-others').click()

      await expectToast('Robin is allergic to peanut')
      expect(findDialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull()
    })
  })
})
