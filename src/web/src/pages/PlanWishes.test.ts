import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ProposalPreferenceDetail, WeekProposalRequest, WeekWishesDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { makeProblemResponse } from '@/test/authFakes'
import { makeUsage } from '@/test/modelUsageFakes'
import { base, buildWeekPath, friday, makeWorld, monday, openPlan, wednesday, type Answers, type PlanApp } from '@/test/planFakes'
import { findDialog, readText } from '@/test/queries'
import { expectToast } from '@/test/toasts'

const week = buildWeekPath(monday)
const makeWish = (over: Partial<ProposalPreferenceDetail>): ProposalPreferenceDetail => ({ kind: 'nights', meal: { tag: 'Soup' }, min: 1, max: null, day: null, foodId: null, foodName: null, met: false, found: null, ...over })

const soupNight = makeWish({})
const noSoup = makeWish({ min: 0, max: 0 })
const noMushroom = makeWish({ kind: 'avoid-food', meal: null, min: null, foodId: 'mushroom', foodName: 'Mushroom' })
const read: WeekWishesDetail = {
  preferences: [soupNight, noSoup, noMushroom],
  nightLimits: [{ day: friday, minutes: 25 }],
  notUnderstood: ['Ben is allergic to nuts'],
  conflicts: [{ kind: 'min-above-max', preferences: [0, 1] }],
}

let asked: WeekProposalRequest[]

async function open(extra: Answers = {}, model: () => Response = () => Response.json(makeUsage())) {
  const app = await openPlan(makeWorld(), {
    [`GET ${base}/model-usage`]: model,
    [`POST ${week}/proposal`]: async (request) => {
      const sent = (await request.json()) as WeekProposalRequest
      asked.push(sent)
      return Response.json({
        days: sent.days.map((day) => ({ day, pick: null, alternates: [], eaters: [], budgetMinutes: null, locked: false, scale: 1, leftovers: null })),
        leftOut: 0,
        preferences: (sent.preferences ?? []).map((preference) => ({ ...makeWish({}), ...preference, foodName: preference.foodId === 'mushroom' ? 'Mushroom' : null, met: preference.kind === 'nights' })),
      })
    },
    ...extra,
  })
  return app
}

const panel = () => findDialog()?.querySelector<HTMLElement>('[data-suggest-panel]') ?? null
const hook = (name: string) => findDialog()!.querySelector<HTMLButtonElement>(`[data-plan-${name}]`)!
const findHooks = (name: string) => [...findDialog()!.querySelectorAll<HTMLElement>(`[data-plan-${name}]`)]
const readLines = () => findHooks('wish').map((line) => readText(line.querySelector('span')))

async function openSuggest(app: PlanApp) {
  const button = () => app.root.querySelector<HTMLButtonElement>('[data-plan-suggest]')!
  await vi.waitFor(() => expect(button().disabled).toBe(false))
  button().click()
  await vi.waitFor(() => expect(panel()).not.toBeNull())
  await vi.waitFor(() => expect(asked).toHaveLength(1))
}

async function showWishBox() {
  await vi.waitFor(() => expect(hook('wish-add')).not.toBeNull())
  hook('wish-add').click()
}

async function typeWish(words: string) {
  if (!hook('wishes-text')) await showWishBox()
  await vi.waitFor(() => expect(hook('wishes-text')).not.toBeNull())
  const box = findDialog()!.querySelector<HTMLTextAreaElement>('textarea')!
  box.value = words
  box.dispatchEvent(new Event('input', { bubbles: true }))
  await vi.waitFor(() => expect(hook('wishes-read').disabled).toBe(false))
}

async function readWords() {
  await typeWish('soup')
  hook('wishes-read').click()
  await vi.waitFor(() => expect(findHooks('wish')).toHaveLength(3))
}

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  asked = []
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the wish box in the Suggest panel', () => {
  it.each([
    ['no model is set up', () => Response.json(makeUsage({ modelConfigured: false }))],
    ['the budget is spent', () => Response.json(makeUsage({ budgetSpent: true }))],
    ['the server is paused', () => Response.json(makeUsage({ serverPaused: true }))],
    ['the usage cannot be read', () => makeProblemResponse(500, 'broken', 'No.')],
  ])('is not offered when %s', async (_, model) => {
    const app = await open({}, model)
    await openSuggest(app)
    await vi.waitFor(() => expect(app.requests.some((request) => request.url.endsWith('/model-usage'))).toBe(true))
    await app.settle()

    expect(findDialog()!.querySelector('[data-plan-wishes]')).toBeNull()
  })

  it('keeps the box away until Add a wish is pressed', async () => {
    const app = await open()
    await openSuggest(app)
    await vi.waitFor(() => expect(hook('wish-add')).not.toBeNull())
    expect(readText(hook('wish-add'))).toBe('Add a wish')
    expect(findDialog()!.querySelector('textarea')).toBeNull()

    hook('wish-add').click()

    await vi.waitFor(() => expect(findDialog()!.querySelector('textarea')).not.toBeNull())
    expect(hook('wish-add')).toBeNull()
  })

  it('reads the words for the chosen days and lists what was understood, what was not and what disagrees, then asks with them', async () => {
    let sent: unknown
    const app = await open({
      [`POST ${week}/wishes`]: async (request) => {
        sent = await request.json()
        return Response.json(read)
      },
    })
    await openSuggest(app)

    await readWords()

    expect(sent).toEqual({ days: [wednesday], text: 'soup' })
    expect(readLines()).toEqual(['One soup night', 'No soup', 'No mushroom'])
    expect(readText(hook('wish-part'))).toBe('“Ben is allergic to nuts”')
    expect(readText(hook('wish-conflict'))).toBe('“One soup night” and “No soup” disagree.')
    await vi.waitFor(() => expect(asked).toHaveLength(2), { timeout: 2000 })
    expect(asked[1]!.preferences).toEqual([
      { kind: 'nights', meal: { tag: 'Soup' }, min: 1 },
      { kind: 'nights', meal: { tag: 'Soup' }, min: 0, max: 0 },
      { kind: 'avoid-food', foodId: 'mushroom' },
    ])
    await vi.waitFor(() => expect(findHooks('wish')[0]!.getAttribute('data-met')).toBe('true'))
    expect(findHooks('wish')[2]!.getAttribute('data-met')).toBe('false')
    expect(readText(findHooks('wish')[2])).toContain('not met')
  })

  it('takes a line off with Remove, the disagreement with it, and asks with what is left', async () => {
    const app = await open({ [`POST ${week}/wishes`]: () => Response.json(read) })
    await openSuggest(app)
    await readWords()

    findHooks('wish')[1]!.querySelector<HTMLButtonElement>('[data-plan-wish-drop]')!.click()

    await vi.waitFor(() => expect(readLines()).toEqual(['One soup night', 'No mushroom']))
    expect(findHooks('wish-conflict')).toHaveLength(0)
    await vi.waitFor(() => expect(asked.at(-1)!.preferences).toHaveLength(2), { timeout: 2000 })
  })

  it('applies a time read for a day to that day only, until it is removed', async () => {
    const app = await open({ [`POST ${week}/wishes`]: () => Response.json(read) })
    await openSuggest(app)
    findDialog()!.querySelector<HTMLButtonElement>(`[data-suggest-day-chip][data-day="${friday}"]`)!.click()

    await readWords()
    expect(readText(hook('wish-limit').querySelector('span'))).toBe('Friday 18 December: 25 minutes or less')
    await vi.waitFor(() => expect(asked.at(-1)!.nights).toEqual([{ day: friday, budgetMinutes: 25 }]), { timeout: 2000 })
    hook('wish-limit-drop').click()

    await vi.waitFor(() => expect(findHooks('wish-limit')).toHaveLength(0))
    await vi.waitFor(() => expect(asked.at(-1)!.nights).toEqual([]), { timeout: 2000 })
  })

  it('says so when nothing was understood', async () => {
    const app = await open({ [`POST ${week}/wishes`]: () => Response.json({ preferences: [], nightLimits: [], notUnderstood: [], conflicts: [] }) })
    await openSuggest(app)
    await typeWish('hmm')

    hook('wishes-read').click()

    await vi.waitFor(() => expect(readText(hook('wishes-nothing'))).toBe('Nothing was understood.'))
    await vi.waitFor(() => expect(asked).toHaveLength(2), { timeout: 2000 })
  })

  it('tells why when the wishes could not be read and keeps the words', async () => {
    const app = await open({ [`POST ${week}/wishes`]: () => makeProblemResponse(503, 'model-unavailable', 'No model is available right now.') })
    await openSuggest(app)
    await typeWish('soup')

    hook('wishes-read').click()

    await expectToast('No model is available right now.')
    expect(findDialog()!.querySelector<HTMLTextAreaElement>('textarea')!.value).toBe('soup')
  })

  it('cannot read blank words or more than 500 characters', async () => {
    const app = await open()
    await openSuggest(app)
    await showWishBox()
    await vi.waitFor(() => expect(hook('wishes-read')).not.toBeNull())
    expect(hook('wishes-read').disabled).toBe(true)

    const box = findDialog()!.querySelector<HTMLTextAreaElement>('textarea')!
    box.value = 'a'.repeat(501)
    box.dispatchEvent(new Event('input', { bubbles: true }))

    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[data-plan-wishes]'))).toContain('501/500'))
    expect(hook('wishes-read').disabled).toBe(true)
  })
})
