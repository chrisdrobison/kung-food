import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useLiveStore } from '@/features/live/useLiveStore'
import { makeProblemResponse } from '@/test/authFakes'
import { hubs } from '@/test/liveHubFake'
import {
  choice,
  clickInToast,
  countSent,
  fake,
  leavePantry,
  makeCupboard,
  makeFreezer,
  makePeas,
  open,
  openItem,
  pantryPath,
  reads,
  resetPantry,
  row,
  sid,
  stateButton,
  type Answers,
  type App,
} from '@/test/pantryPage'
import { readText } from '@/test/queries'
import { householdId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))

const statePath = `${pantryPath}/stock/${sid(1)}/state`
const amount = { quantity: { numerator: '1', denominator: '2' }, unit: 'kg' }
const state = (app: App, food = 'peas') => row(app, food)!.getAttribute('data-state')
const countChanges = (app: App) => countSent(app, 'PUT', '/state')
const wait = (ms: number) => vi.advanceTimersByTimeAsync(ms)

/** The page with peas and flour, its timers stopped so that the wait after a tap can be told. */
async function openStill(extra: Answers = {}) {
  const app = await open(extra)
  await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
  return app
}

async function tap(app: App, times = 1, food = 'peas') {
  for (let at = 0; at < times; at++) {
    stateButton(app, food).click()
    await wait(0)
  }
}

beforeEach(async () => {
  await resetPantry()
  fake.pantry = { locations: [makeFreezer([makePeas(), { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Have' }]), makeCupboard()], version: 3 }
})
afterEach(leavePantry)

describe('the state on a row', () => {
  it('is a button named by the item, the state and the next one', async () => {
    const app = await openStill()

    expect(readText(stateButton(app, 'peas'))).toBe('Have')
    expect(stateButton(app, 'peas').getAttribute('aria-label')).toBe('Peas: Have, change to Low')
  })

  it('shows two quick taps at once and sends them as one change when the taps stop', async () => {
    const app = await openStill()

    await tap(app, 2)

    expect(state(app)).toBe('Out')
    await wait(599)
    expect(countChanges(app)).toBe(0)
    await wait(1)
    await vi.waitFor(() => expect(fake.sent.state).toEqual({ state: 'Out' }))
    expect(countChanges(app)).toBe(1)
    await expectToast('Peas: Out.')
  })

  it('sends nothing when the taps come round to where they began', async () => {
    const app = await openStill()

    await tap(app, 3)
    await wait(2000)

    expect(state(app)).toBe('Have')
    expect(countChanges(app)).toBe(0)
    expect(readToasts()).toEqual([])
  })

  it('puts back the state, the amount and the use-by date from before the first tap on Undo', async () => {
    fake.pantry.locations[0]!.stock[0] = { ...makePeas('Low'), amount, useBy: '2030-01-01' }
    const app = await openStill()

    await tap(app)
    await wait(600)
    await expectToast('Peas: Out.')
    clickInToast('Undo')

    await vi.waitFor(() => expect(fake.sent.stocks).toEqual({ entries: [{ stockId: sid(1), state: 'Low', amount, useBy: '2030-01-01' }] }))
    await vi.waitFor(() => expect(state(app)).toBe('Low'))
  })

  it('says why the Undo was refused', async () => {
    const app = await openStill({ [`PUT ${pantryPath}/stock`]: () => makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') })

    await tap(app)
    await wait(600)
    await expectToast('Peas: Low.')
    clickInToast('Undo')

    await expectToast('Something went wrong.')
  })

  it('goes back to what it was, and says why, when the change is refused', async () => {
    const app = await openStill({ [`PUT ${statePath}`]: () => makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') })

    await tap(app, 2)
    await wait(600)

    await expectToast('Something went wrong.')
    await vi.waitFor(() => expect(state(app)).toBe('Have'))
  })

  it.each([
    ['another item’s state is pressed', (app: App) => tap(app, 1, 'flour')],
    ['another item is opened', (app: App) => row(app, 'flour')!.querySelector<HTMLButtonElement>('[data-pantry-open]')!.click()],
    ['the page is left', (app: App) => app.router.push('/shopping')],
    [
      'the app is hidden',
      () => {
        vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden')
        document.dispatchEvent(new Event('visibilitychange'))
      },
    ],
  ])('sends a waiting change at once when %s', async (_, act) => {
    const app = await openStill()
    await tap(app)

    await act(app)
    await wait(0)

    await vi.waitFor(() => expect(fake.sent.state).toEqual({ state: 'Low' }), { interval: 1, timeout: 500 })
    expect(countChanges(app)).toBe(1)
  })

  it('keeps the tapped state while a change from another device is read', async () => {
    const app = await openStill()
    useLiveStore().connect(() => Promise.resolve(householdId))
    await vi.waitFor(() => expect(useLiveStore().live).toBe(true))
    await wait(50)
    await tap(app)
    const before = reads(app)
    fake.pantry = { ...fake.pantry, version: 9 }

    hubs[0]!.emit({ entity: 'pantry', version: 9 })
    await wait(50)

    expect(reads(app)).toBe(before + 1)
    expect(state(app)).toBe('Low')
  })

  it('sends a state chosen in the panel at once, with the same toast', async () => {
    const app = await openStill()
    vi.useRealTimers()
    await openItem(app, 'peas')

    choice('state', 'Out').click()

    await vi.waitFor(() => expect(fake.sent.state).toEqual({ state: 'Out' }))
    await expectToast('Peas: Out.')
    expect(state(app)).toBe('Out')
  })
})
