import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PlannedMealDetail, ProposedRecipeDetail, WeekPlanDetail, WeekProposalDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, problem } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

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

const planned = (id: string, day: string): PlannedMealDetail => ({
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
const plan = (meals: PlannedMealDetail[]): WeekPlanDetail => ({ week: '2026-12-14', eaters: [sam], meals, addedToShoppingAt: null, householdAvoidsFoods: false })
const recipe = (recipeId: string, title: string, reasons: string[] = ['Never cooked']): ProposedRecipeDetail => ({ recipeId, title, reasons })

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

const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const button = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector<HTMLButtonElement>('[data-plan-suggest]')!
const hook = (name: string) => dialog()!.querySelector<HTMLButtonElement>(`[data-plan-${name}]`)!
const hooks = (name: string) => [...dialog()!.querySelectorAll<HTMLElement>(`[data-plan-${name}]`)]
const dayBox = (day: string) => dialog()!.querySelector<HTMLElement>(`[data-plan-suggest-day][data-day="${day}"] [role="checkbox"]`)!
const ticks = () => hooks('suggest-day').map((row) => row.querySelector('[role="checkbox"]')!.getAttribute('aria-checked') === 'true')
const proposedDay = (day: string) => dialog()!.querySelector<HTMLElement>(`[data-plan-proposed-day][data-day="${day}"]`)!

async function openDialog(app: Awaited<ReturnType<typeof open>>) {
  await vi.waitFor(() => expect(button(app).disabled).toBe(false))
  button(app).click()
  await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-suggest-dialog]')).not.toBeNull())
}

async function suggest(app: Awaited<ReturnType<typeof open>>) {
  await openDialog(app)
  hook('suggest-go').click()
  await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull())
}

const proposal = (): WeekProposalDetail => ({
  days: [
    { day: wednesday, pick: recipe(dalId, 'Dal', ['Ada and Sam loved it', 'Not cooked for 6 weeks']), alternates: [recipe(breadId, 'Soda bread'), recipe(stewId, 'Stew')], eaters: [sam], budgetMinutes: null },
    { day: thursday, pick: recipe(pieId, 'Pie'), alternates: [], eaters: [sam], budgetMinutes: null },
  ],
  leftOut: 0,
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
    current = plan([planned('m1', friday)])
    const app = await open()
    await openDialog(app)

    expect(hooks('suggest-day').map((row) => row.getAttribute('data-day'))).toEqual(['2026-12-16', '2026-12-17', '2026-12-18', '2026-12-19', '2026-12-20'])
    expect(ticks()).toEqual([true, true, false, true, true])
    expect(text(hooks('suggest-day')[2])).toContain('1 meal planned')
  })

  it('is off with the reason offline and when every day of the shown week is past', async () => {
    current = plan([])
    const app = await open()
    await vi.waitFor(() => expect(button(app).disabled).toBe(false))
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))
    await vi.waitFor(() => expect(button(app).disabled).toBe(true))
    expect(text(app.root.querySelector('[data-plan-suggest-reason]'))).toBe('Suggesting meals needs a connection.')
  })

  it('is off with words when the week is over', async () => {
    vi.setSystemTime(new Date(2026, 11, 22, 10, 0))
    current = plan([])
    const app = await open({
      [`GET ${base}/week-plans/2026-12-14`]: () => Response.json(current),
      [`GET ${base}/week-plans/2026-12-07`]: () => Response.json({ ...current, week: '2026-12-07' }),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-week]')).not.toBeNull())
    app.root.querySelector<HTMLButtonElement>('[data-plan-prev]')!.click()
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-suggest]')).not.toBeNull())
    expect(button(app).disabled).toBe(true)
    expect(text(app.root.querySelector('[data-plan-suggest-reason]'))).toContain('This week is over')
  })

  it('sends the ticked days with today and shows each pick with its reasons and its alternates', async () => {
    current = plan([planned('m1', friday)])
    let sent: unknown = null
    const app = await open({
      [`POST ${weekPath}/proposal`]: async (request) => {
        sent = await request.json()
        return Response.json(proposal())
      },
    })
    await openDialog(app)

    dayBox(thursday).click()
    await vi.waitFor(() => expect(ticks()).toEqual([true, false, false, true, true]))
    hook('suggest-go').click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull())

    expect(sent).toEqual({ days: [wednesday, '2026-12-19', '2026-12-20'], today: wednesday, without: [], nights: [] })
    const day = proposedDay(wednesday)
    expect(day.querySelector('[data-plan-proposed-pick]')!.getAttribute('data-recipe-id')).toBe(dalId)
    expect(text(day.querySelector('[data-plan-proposed-pick] a'))).toBe('Dal')
    expect(day.querySelector('[data-plan-proposed-pick] a')!.getAttribute('href')).toBe(`/recipes/${dalId}`)
    expect([...day.querySelectorAll('[data-plan-proposed-reason]')].map(text)).toEqual(['Ada and Sam loved it', 'Not cooked for 6 weeks'])
    expect([...day.querySelectorAll('[data-plan-proposed-alternate]')].map((row) => row.getAttribute('data-recipe-id'))).toEqual([breadId, stewId])
  })

  it('names the recipe and the day on every control that uses an alternate or leaves a day out', async () => {
    current = plan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json(proposal()) })
    await suggest(app)

    const labels = hooks('proposed-use').map((control) => control.getAttribute('aria-label'))
    expect(labels).toEqual(['Use Soda bread on Wednesday 16 December', 'Use Stew on Wednesday 16 December'])
    expect(hooks('proposed-drop').map((control) => control.getAttribute('aria-label'))).toEqual([
      'Leave out Dal on Wednesday 16 December',
      'Leave out Pie on Thursday 17 December',
    ])
  })

  it('swaps an alternate with the days pick', async () => {
    current = plan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json(proposal()) })
    await suggest(app)

    proposedDay(wednesday).querySelectorAll<HTMLButtonElement>('[data-plan-proposed-use]')[0]!.click()

    await vi.waitFor(() => expect(proposedDay(wednesday).querySelector('[data-plan-proposed-pick]')!.getAttribute('data-recipe-id')).toBe(breadId))
    expect([...proposedDay(wednesday).querySelectorAll('[data-plan-proposed-alternate]')].map((row) => row.getAttribute('data-recipe-id'))).toEqual([dalId, stewId])
  })

  it('drops a day and adds only the rest, sending the picks as they stand', async () => {
    current = plan([])
    let sent: unknown = null
    const added = plan([{ ...planned('n1', wednesday), recipeId: breadId, title: 'Soda bread' }])
    const app = await open({
      [`POST ${weekPath}/proposal`]: () => Response.json(proposal()),
      [`POST ${weekPath}/proposal/accepted`]: async (request) => {
        sent = await request.json()
        return Response.json(added)
      },
    })
    await suggest(app)

    proposedDay(wednesday).querySelectorAll<HTMLButtonElement>('[data-plan-proposed-use]')[0]!.click()
    await vi.waitFor(() => expect(proposedDay(wednesday).querySelector('[data-plan-proposed-pick]')!.getAttribute('data-recipe-id')).toBe(breadId))
    proposedDay(thursday).querySelector<HTMLButtonElement>('[data-plan-proposed-drop]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector(`[data-plan-proposed-day][data-day="${thursday}"]`)).toBeNull())
    hook('suggest-accept').click()

    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).toBeNull())
    expect(sent).toEqual({ picks: [{ day: wednesday, recipeId: breadId, eaterIds: [sam.id] }] })
    await vi.waitFor(() => expect(app.root.textContent).toContain('Soda bread'))
  })

  it('asks for others leaving out every recipe shown so far, picks and alternates', async () => {
    current = plan([])
    const sent: unknown[] = []
    const app = await open({
      [`POST ${weekPath}/proposal`]: async (request) => {
        sent.push(await request.json())
        return Response.json(sent.length === 1 ? proposal() : { days: [{ day: wednesday, pick: recipe('77777777-0000-4000-8000-000000000001', 'Rice'), alternates: [], eaters: [sam], budgetMinutes: null }] })
      },
    })
    await suggest(app)

    hook('suggest-others').click()
    await vi.waitFor(() => expect(proposedDay(wednesday).querySelector('[data-plan-proposed-pick] a')!.textContent).toBe('Rice'))
    expect((sent[1] as { without: string[]; days: string[] }).without).toEqual([dalId, breadId, stewId, pieId])
    expect((sent[1] as { days: string[] }).days).toEqual([wednesday, thursday])
  })

  it('says so when no recipe can be suggested', async () => {
    current = plan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json({ days: [{ day: wednesday, pick: null, alternates: [], eaters: [sam], budgetMinutes: null }] }) })
    await openDialog(app)

    hook('suggest-go').click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-suggest-empty]')).not.toBeNull())
    expect(dialog()!.querySelector('[data-plan-proposed-day]')).toBeNull()
  })

  it('says how many recipes were left out because someone does not eat an ingredient, and nothing when none were', async () => {
    current = plan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json({ ...proposal(), leftOut: 3 }) })
    await suggest(app)

    const line = dialog()!.querySelector('[data-plan-suggest-left-out]')!
    expect(text(line)).toBe('3 recipes were left out for foods someone does not eat; only recognised ingredient lines are checked.')
    expect(line.getAttribute('data-count')).toBe('3')
  })

  it('says it in the singular for one recipe', async () => {
    current = plan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json({ ...proposal(), leftOut: 1 }) })
    await suggest(app)

    expect(text(dialog()!.querySelector('[data-plan-suggest-left-out]'))).toBe('1 recipe was left out for a food someone does not eat; only recognised ingredient lines are checked.')
  })

  it('has no left-out line when none were left out', async () => {
    current = plan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json(proposal()) })
    await suggest(app)

    expect(dialog()!.querySelector('[data-plan-suggest-left-out]')).toBeNull()
  })

  it('explains an empty answer by the recipes left out', async () => {
    current = plan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json({ days: [{ day: wednesday, pick: null, alternates: [], eaters: [sam], budgetMinutes: null }], leftOut: 2 }) })
    await openDialog(app)

    hook('suggest-go').click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-suggest-empty]')).not.toBeNull())

    expect(text(dialog()!.querySelector('[data-plan-suggest-empty]'))).toBe('There is no recipe to suggest.')
    expect(text(dialog()!.querySelector('[data-plan-suggest-left-out]'))).toBe('2 recipes were left out for foods someone does not eat; only recognised ingredient lines are checked.')
  })

  it('shows a day with no recipe left as such', async () => {
    current = plan([])
    const app = await open({
      [`POST ${weekPath}/proposal`]: () =>
        Response.json({ days: [{ day: wednesday, pick: recipe(dalId, 'Dal'), alternates: [], eaters: [sam], budgetMinutes: null }, { day: thursday, pick: null, alternates: [], eaters: [sam], budgetMinutes: null }] }),
    })
    await suggest(app)

    expect(proposedDay(thursday).querySelector('[data-plan-proposed-none]')).not.toBeNull()
    expect(hooks('suggest-accept')).toHaveLength(1)
  })

  it('shows a refusal of the proposal in the sheet', async () => {
    current = plan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => problem(400, 'proposal-days-invalid', 'Name at least one day.') })
    await openDialog(app)

    hook('suggest-go').click()

    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-problem]')).not.toBeNull())
    expect(dialog()!.querySelector('[data-plan-proposed-day]')).toBeNull()
  })

  it('shows a refusal of the add in the sheet and keeps it open', async () => {
    current = plan([])
    const app = await open({
      [`POST ${weekPath}/proposal`]: () => Response.json(proposal()),
      [`POST ${weekPath}/proposal/accepted`]: () => problem(409, 'plan-day-full', 'A day holds at most 12 meals.'),
    })
    await suggest(app)

    hook('suggest-accept').click()

    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-problem]')).not.toBeNull())
    expect(text(dialog()!.querySelector('[data-plan-problem]'))).toContain('12 meals')
    expect(dialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull()
  })

  it('tells each meal refused for an allergy in one sentence, with who and which food, and keeps the sheet open', async () => {
    current = plan([])
    const app = await open({
      [`POST ${weekPath}/proposal`]: () => Response.json(proposal()),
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

    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-problem]')).not.toBeNull())
    const lines = [...dialog()!.querySelectorAll('[data-plan-problem] p.break-words')].map((line) => text(line))
    expect(lines).toEqual(['Nothing was added.', 'Lentil soup on Wednesday 16 December: Robin is allergic to peanut.'])
    expect(dialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull()
  })

  it('announces that it is looking and what it found', async () => {
    current = plan([])
    const app = await open({ [`POST ${weekPath}/proposal`]: () => Response.json(proposal()) })
    await suggest(app)

    expect(dialog()!.querySelector('[role="status"]')!.textContent).toBe('Showing suggested meals.')
  })
  describe('who is eating and how long the cook has, night by night', () => {
    const ada = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Ada' }
    const chip = (day: string, id: string) => dialog()!.querySelector<HTMLButtonElement>(`[data-plan-suggest-day][data-day="${day}"] [data-eater-id="${id}"]`)!
    const limitOf = (day: string) => dialog()!.querySelector<HTMLSelectElement>(`[data-plan-suggest-day][data-day="${day}"] [data-plan-suggest-limit] select`)!

    it('shows each ticked day with everyone eating and no time limit, and leaves a day alone that is not ticked', async () => {
      current = { ...plan([planned('m1', friday)]), eaters: [sam, ada] }
      const app = await open()
      await openDialog(app)

      expect(chip(wednesday, sam.id).getAttribute('aria-pressed')).toBe('true')
      expect(chip(wednesday, ada.id).getAttribute('aria-pressed')).toBe('true')
      expect(limitOf(wednesday).value).toBe('')
      expect([...limitOf(wednesday).options].map((option) => option.textContent)).toEqual(['Any', '30 minutes', '45 minutes', '60 minutes'])
      expect(dialog()!.querySelector(`[data-plan-suggest-day][data-day="${friday}"] [data-plan-suggest-night]`)).toBeNull()
    })

    it('sends the eaters and the limit of only the nights that differ from everyone with no limit', async () => {
      current = { ...plan([]), eaters: [sam, ada] }
      let sent: { nights: unknown } | null = null
      const app = await open({
        [`POST ${weekPath}/proposal`]: async (request) => {
          sent = await request.json()
          return Response.json(proposal())
        },
      })
      await openDialog(app)

      chip(wednesday, ada.id).click()
      await vi.waitFor(() => expect(chip(wednesday, ada.id).getAttribute('aria-pressed')).toBe('false'))
      limitOf(thursday).value = '45'
      limitOf(thursday).dispatchEvent(new Event('change'))
      hook('suggest-go').click()
      await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-proposed-day]')).not.toBeNull())

      expect(sent!.nights).toEqual([
        { day: wednesday, eaterIds: [sam.id] },
        { day: thursday, budgetMinutes: 45 },
      ])
    })

    it('keeps at least one eater on a night', async () => {
      current = { ...plan([]), eaters: [sam, ada] }
      const app = await open()
      await openDialog(app)

      chip(wednesday, ada.id).click()
      await vi.waitFor(() => expect(chip(wednesday, ada.id).getAttribute('aria-pressed')).toBe('false'))
      chip(wednesday, sam.id).click()

      await vi.waitFor(() => expect(chip(wednesday, sam.id).getAttribute('aria-pressed')).toBe('true'))
    })

    it('asks nothing about who is eating when there is one eater', async () => {
      current = plan([])
      const app = await open()
      await openDialog(app)

      expect(dialog()!.querySelector('[data-plan-suggest-eaters]')).toBeNull()
      expect(limitOf(wednesday)).not.toBeNull()
    })

    it('says who and how long a proposed night was for and adds its meal for those eaters', async () => {
      current = { ...plan([]), eaters: [sam, ada] }
      let accepted: unknown = null
      const app = await open({
        [`POST ${weekPath}/proposal`]: () =>
          Response.json({ days: [{ day: wednesday, pick: recipe(dalId, 'Dal', ['Ready in 25 minutes']), alternates: [], eaters: [sam], budgetMinutes: 30 }], leftOut: 0 }),
        [`POST ${weekPath}/proposal/accepted`]: async (request) => {
          accepted = await request.json()
          return Response.json(plan([]))
        },
      })
      await suggest(app)

      expect(text(proposedDay(wednesday).querySelector('[data-plan-proposed-night]'))).toBe('Sam · 30 minutes or less')
      hook('suggest-accept').click()
      await vi.waitFor(() => expect(accepted).not.toBeNull())
      expect(accepted).toEqual({ picks: [{ day: wednesday, recipeId: dalId, eaterIds: [sam.id] }] })
    })
  })
})
