import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ModelUsageDetail, ProposalPreferenceDetail, WeekPlanDetail, WeekProposalDetail, WeekWishesDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const weekPath = `${base}/week-plans/2026-12-14`
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
const friday = '2026-12-18'

const week: WeekPlanDetail = { week: '2026-12-14', eaters: [sam], meals: [], addedToShoppingAt: null }
const makeUsage = (over: Partial<ModelUsageDetail> = {}): ModelUsageDetail => ({ modelConfigured: true, budgetSpent: false, serverPaused: false, spentUsd: 0, capUsd: 1, calls: 0, resetsAt: '2027-01-01T00:00:00Z', ...over })
const makeWish = (over: Partial<ProposalPreferenceDetail>): ProposalPreferenceDetail => ({ kind: 'nights', meal: { tag: 'Soup' }, min: 1, max: null, day: null, foodId: null, foodName: null, met: false, found: null, ...over })

const soup = makeWish({})
const noSoup = makeWish({ min: 0, max: 0 })
const noMushroom = makeWish({ kind: 'avoid-food', meal: null, min: null, foodId: 'mushroom', foodName: 'Mushroom' })
const read: WeekWishesDetail = {
  preferences: [soup, noSoup, noMushroom],
  nightLimits: [{ day: friday, minutes: 25 }],
  notUnderstood: ['Ben is allergic to nuts'],
  conflicts: [{ kind: 'min-above-max', preferences: [0, 1] }],
}
const emptyProposal: WeekProposalDetail = { days: [], leftOut: 0, preferences: [] }

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
async function open(extra: Answers = {}, model: () => Response = () => Response.json(makeUsage())) {
  stubViewport(1360)
  stubContainerWidth(1120)
  return mountRoutedApp(
    '/plan',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${weekPath}`]: () => Response.json(week),
      [`GET ${base}/model-usage`]: model,
      ...extra,
    },
    true,
  )
}
type Mounted = Awaited<ReturnType<typeof open>>

const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')!
const hook = (name: string) => dialog().querySelector<HTMLButtonElement>(`[data-plan-${name}]`)!
const findHooks = (name: string) => [...dialog().querySelectorAll<HTMLElement>(`[data-plan-${name}]`)]

async function openDialog(app: Mounted) {
  const button = () => app.root.querySelector<HTMLButtonElement>('[data-plan-suggest]')!
  await vi.waitFor(() => expect(button().disabled).toBe(false))
  button().click()
  await vi.waitFor(() => expect(dialog().querySelector('[data-plan-suggest-dialog]')).not.toBeNull())
}

async function typeWish(words: string) {
  await vi.waitFor(() => expect(hook('wishes-text')).not.toBeNull())
  const box = dialog().querySelector<HTMLTextAreaElement>('textarea')!
  box.value = words
  box.dispatchEvent(new Event('input', { bubbles: true }))
  await vi.waitFor(() => expect(hook('wishes-read').disabled).toBe(false))
}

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

describe('the wish box on the Suggest sheet', () => {
  it.each([
    ['no model is set up', () => Response.json(makeUsage({ modelConfigured: false }))],
    ['the budget is spent', () => Response.json(makeUsage({ budgetSpent: true }))],
    ['the server is paused', () => Response.json(makeUsage({ serverPaused: true }))],
    ['the usage cannot be read', () => makeProblemResponse(500, 'broken', 'No.')],
  ])('is not offered when %s', async (_, model) => {
    const app = await open({}, model)
    await openDialog(app)
    await vi.waitFor(() => expect(app.requests.some((request) => request.url.endsWith('/model-usage'))).toBe(true))
    await app.settle()

    expect(dialog().querySelector('[data-plan-wishes]')).toBeNull()
  })

  it('reads the words for the ticked days and lists what was understood, what was not and what disagrees, applying nothing', async () => {
    let sent: { days: string[]; text: string } | undefined
    const app = await open({
      [`POST ${weekPath}/wishes`]: async (request) => {
        sent = await request.json()
        return Response.json(read)
      },
    })
    await openDialog(app)
    await typeWish('one soup night, no soup, no mushroom, Friday in 25 minutes, Ben is allergic to nuts')

    hook('wishes-read').click()
    await vi.waitFor(() => expect(findHooks('wish')).toHaveLength(3))

    expect(sent).toEqual({ days: ['2026-12-16', '2026-12-17', '2026-12-18', '2026-12-19', '2026-12-20'], text: 'one soup night, no soup, no mushroom, Friday in 25 minutes, Ben is allergic to nuts' })
    expect(findHooks('wish').map((line) => readText(line.querySelector('span')))).toEqual(['One soup night', 'No soup', 'No mushroom'])
    expect(readText(hook('wish-limit').querySelector('span'))).toBe('Friday 18 December: 25 minutes or less')
    expect(readText(hook('wish-part'))).toBe('“Ben is allergic to nuts”')
    expect(readText(hook('wish-conflict'))).toBe('“One soup night” and “No soup” disagree.')
    expect(app.requests.filter((request) => request.method === 'POST' && request.url.endsWith('/proposal'))).toHaveLength(0)
  })

  it('takes a line off with Remove and the disagreement with it', async () => {
    const app = await open({ [`POST ${weekPath}/wishes`]: () => Response.json(read) })
    await openDialog(app)
    await typeWish('soup')
    hook('wishes-read').click()
    await vi.waitFor(() => expect(findHooks('wish')).toHaveLength(3))

    findHooks('wish')[1]!.querySelector<HTMLButtonElement>('[data-plan-wish-drop]')!.click()

    await vi.waitFor(() => expect(findHooks('wish').map((line) => readText(line.querySelector('span')))).toEqual(['One soup night', 'No mushroom']))
    expect(findHooks('wish-conflict')).toHaveLength(0)
  })

  it('sends what is left as the preferences, and the limit as that night’s time, only when Suggest is pressed', async () => {
    let proposed: { preferences?: unknown[]; nights?: { day: string; budgetMinutes?: number }[] } | undefined
    const app = await open({
      [`POST ${weekPath}/wishes`]: () => Response.json(read),
      [`POST ${weekPath}/proposal`]: async (request) => {
        proposed = await request.json()
        return Response.json(emptyProposal)
      },
    })
    await openDialog(app)
    await typeWish('soup')
    hook('wishes-read').click()
    await vi.waitFor(() => expect(findHooks('wish')).toHaveLength(3))
    findHooks('wish')[1]!.querySelector<HTMLButtonElement>('[data-plan-wish-drop]')!.click()
    await vi.waitFor(() => expect(findHooks('wish')).toHaveLength(2))

    hook('suggest-go').click()

    await vi.waitFor(() => expect(proposed).toBeDefined())
    expect(proposed!.preferences).toEqual([
      { kind: 'nights', meal: { tag: 'Soup' }, min: 1 },
      { kind: 'avoid-food', foodId: 'mushroom' },
    ])
    expect(proposed!.nights).toEqual([{ day: friday, budgetMinutes: 25 }])
  })

  it('drops a limit with Remove and sends no time for that night', async () => {
    let proposed: { nights?: unknown[] } | undefined
    const app = await open({
      [`POST ${weekPath}/wishes`]: () => Response.json(read),
      [`POST ${weekPath}/proposal`]: async (request) => {
        proposed = await request.json()
        return Response.json(emptyProposal)
      },
    })
    await openDialog(app)
    await typeWish('soup')
    hook('wishes-read').click()
    await vi.waitFor(() => expect(findHooks('wish-limit')).toHaveLength(1))

    hook('wish-limit-drop').click()
    await vi.waitFor(() => expect(findHooks('wish-limit')).toHaveLength(0))
    hook('suggest-go').click()

    await vi.waitFor(() => expect(proposed).toBeDefined())
    expect(proposed!.nights).toEqual([])
  })

  it('says so when nothing was understood', async () => {
    const app = await open({ [`POST ${weekPath}/wishes`]: () => Response.json({ preferences: [], nightLimits: [], notUnderstood: [], conflicts: [] }) })
    await openDialog(app)
    await typeWish('hmm')

    hook('wishes-read').click()

    await vi.waitFor(() => expect(readText(hook('wishes-nothing'))).toBe('Nothing was understood.'))
  })

  it('tells why when the wishes could not be read and keeps the words', async () => {
    const app = await open({ [`POST ${weekPath}/wishes`]: () => makeProblemResponse(503, 'model-unavailable', 'No model is available right now.') })
    await openDialog(app)
    await typeWish('soup')

    hook('wishes-read').click()

    await expectToast('No model is available right now.')
    expect(dialog().querySelector<HTMLTextAreaElement>('textarea')!.value).toBe('soup')
  })

  it('cannot read blank words or more than 500 characters', async () => {
    const app = await open()
    await openDialog(app)
    await vi.waitFor(() => expect(hook('wishes-read')).not.toBeNull())
    expect(hook('wishes-read').disabled).toBe(true)

    const box = dialog().querySelector<HTMLTextAreaElement>('textarea')!
    box.value = 'a'.repeat(501)
    box.dispatchEvent(new Event('input', { bubbles: true }))

    await vi.waitFor(() => expect(readText(dialog().querySelector('[data-plan-wishes]'))).toContain('501/500'))
    expect(hook('wishes-read').disabled).toBe(true)
  })
})
