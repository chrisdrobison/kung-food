import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, linkedSoup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { setVisibility } from '@/test/pageVisibility'
import { readText } from '@/test/queries'

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`
const timersKey = `kf-cook-timers:${soupId}`

const supper: RecipeDetail = {
  ...linkedSoup,
  stepGroups: [
    {
      id: 's1',
      name: null,
      steps: [
        { id: 'a', text: 'Chop the onion.', links: [] },
        { id: 'b', text: 'Sear 2 minutes a side, then rest 45 seconds.', links: [] },
        { id: 'c', text: 'Simmer for 30 minutes.', links: [] },
        { id: 'd', text: 'Bake at 180 degrees for 8 to 10 minutes.', links: [] },
        { id: 'e', text: 'Simmer the lentils for 20 minutes.', links: [{ lineId: 'oil', start: 11, length: 7 }] },
        { id: 'f', text: 'Serve hot.', links: [] },
      ],
    },
  ],
}

const buildAnswerRoutes = (detail: RecipeDetail = supper) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [recipePath]: () => Response.json(detail),
})

const mounted: { unmount: () => void }[] = []

async function openCook(query = '', detail: RecipeDetail = supper) {
  stubViewport(390)
  stubContainerWidth(390)
  const app = await mountRoutedApp(`/recipes/${soupId}/cook${query}`, buildAnswerRoutes(detail), true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-cook-mode]')).not.toBeNull())
  mounted.push(app)
  return app
}
type Mounted = Awaited<ReturnType<typeof openCook>>

const byLabel = (app: Mounted, label: string) => app.root.querySelector<HTMLElement>(`[aria-label="${label}"]`)!
const tap = async (app: Mounted, label: string) => {
  const target = byLabel(app, label)
  expect(target, label).not.toBeNull()
  target.click()
  await flushPromises()
}
const findAllRows = (app: Mounted) => [...app.root.querySelectorAll<HTMLElement>('[data-timer-id]')]
const rowNames = (app: Mounted) => findAllRows(app).map((row) => row.querySelector('[data-timer-name]')!.textContent!.trim())
const readClockOf = (app: Mounted, name: string) =>
  findAllRows(app)
    .find((row) => row.getAttribute('aria-label') === `${name} timer`)
    ?.querySelector('[data-timer-clock]')
    ?.textContent?.trim()
/** Expects a timer clock to be within one second of the expected time. */
const expectClockNear = (app: Mounted, name: string, expected: string) => {
  const seconds = (clock: string | undefined) => (clock ?? '').split(':').reduce((sum, part) => sum * 60 + Number(part), 0)
  expect(Math.abs(seconds(readClockOf(app, name)) - seconds(expected)), `${readClockOf(app, name)} is not near ${expected}`).toBeLessThanOrEqual(1)
}
const stepText = (app: Mounted) => app.root.querySelector('[data-cook-text]')!.textContent!.replace(/\s+/g, ' ').trim()
const heading = (app: Mounted) => app.root.querySelector('[data-cook-heading]')!.textContent!.trim()
const next = async (app: Mounted, times = 1) => {
  for (let i = 0; i < times; i++) {
    app.button('Next').click()
    await flushPromises()
  }
}
const spokenAnnouncement = (app: Mounted) => app.root.querySelector('[data-timer-announcement]')!.textContent!.trim()

const advanceTime = async (ms: number) => {
  await vi.advanceTimersByTimeAsync(ms)
  await flushPromises()
}

const audio = { contexts: 0, resumes: 0, starts: 0, state: 'running' }
class FakeAudioContext {
  state = audio.state
  currentTime = 0
  destination = {}
  constructor() {
    audio.contexts++
  }
  resume = async () => {
    audio.resumes++
    this.state = 'running'
  }
  close = async () => {}
  createGain = () => ({ gain: { setValueAtTime() {}, exponentialRampToValueAtTime() {} }, connect() {} })
  createOscillator = () => ({
    frequency: { value: 0 },
    connect() {},
    start: () => {
      audio.starts++
    },
    stop() {},
  })
}

beforeEach(async () => {
  localStorage.clear()
  sessionStorage.clear()
  await clearOffline()
  Object.assign(audio, { contexts: 0, resumes: 0, starts: 0, state: 'running' })
  vi.stubGlobal('AudioContext', FakeAudioContext)
  Object.defineProperty(navigator, 'vibrate', { configurable: true, value: vi.fn(() => true) })
  vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval', 'Date'] })
  vi.setSystemTime(new Date('2026-12-09T18:00:00Z'))
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  setVisibility('visible')
  delete (navigator as { vibrate?: unknown }).vibrate
})

const findTimeButtons = (app: Mounted) => [...app.root.querySelectorAll<HTMLButtonElement>('[data-time-button]')]
const startTime = async (app: Mounted, words: string) => {
  findTimeButtons(app).find((button) => button.textContent!.trim() === words)!.click()
  await flushPromises()
}
const findLarge = (app: Mounted, name: string) => app.root.querySelector<HTMLElement>(`[data-cook-timer][aria-label="${name} timer"]`)
const listedNames = (app: Mounted) => [...app.root.querySelectorAll('[data-timer-tray] [data-timer-name]')].map((name) => name.textContent!.trim())

describe('times in a step', () => {
  it('shows no timer button for a step with no time', async () => {
    const app = await openCook('?step=1')
    expect(findTimeButtons(app)).toHaveLength(0)
    expect(app.root.querySelector('[data-timer-tray]')).toBeNull()
  })

  it('shows a time as a 60 px button under the step, and the text stays as written', async () => {
    const app = await openCook('?step=3')
    const [button] = findTimeButtons(app)
    expect(button!.textContent!.trim()).toBe('Start 30 min')
    expect(button!.closest('[data-cook-text]')).toBeNull()
    expect(button!.className).toContain('min-h-15!')
    expect(stepText(app)).toBe('Simmer for 30 minutes.')
  })

  it('offers only the time, not the temperature, and says a range starts at its lower end', async () => {
    const app = await openCook('?step=4')
    expect(findTimeButtons(app).map((button) => button.textContent!.trim())).toEqual(['Start 8 min, the lower end of 8 to 10 minutes'])
  })

  it('finds each time of a step', async () => {
    const app = await openCook('?step=2')
    expect(findTimeButtons(app).map((button) => button.textContent!.trim())).toEqual(['Start 2 min', 'Start 45 sec'])
  })
})

describe('starting and watching a timer', () => {
  it('stands large in place of its button, counting down, and is not also a row', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    expect(findTimeButtons(app)).toHaveLength(0)
    expect(readClockOf(app, 'Step 3')).toBe('30:00')
    expect(app.root.querySelector('[data-timer-tray]')).toBeNull()
    expect(document.activeElement).toBe(findLarge(app, 'Step 3'))
    await advanceTime(65_000)
    expectClockNear(app, 'Step 3', '28:55')
  })

  it('is a row on other steps, and pressing it goes back', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    await next(app, 2)
    expect(heading(app)).toBe('Step 5 of 6')
    expect(listedNames(app)).toEqual(['Step 3'])
    await advanceTime(10_000)
    expectClockNear(app, 'Step 3', '29:50')
    await tap(app, 'Step 3, go to step 3')
    expect(heading(app)).toBe('Step 3 of 6')
    expect(findLarge(app, 'Step 3')).not.toBeNull()
  })

  it('caps the height of the rows', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    await next(app)
    const list = app.root.querySelector('[data-timer-tray] ul')!
    expect(list.className).toContain('overflow-y-auto')
    expect(list.className).toContain('max-h-')
  })

  it('names two timers from one step by their length, and lists the nearest to its end first', async () => {
    const app = await openCook('?step=2')
    await startTime(app, 'Start 2 min')
    await startTime(app, 'Start 45 sec')
    expect(app.root.querySelectorAll('[data-cook-timer]')).toHaveLength(2)
    expect([...app.root.querySelectorAll('[data-timer-length]')].map((label) => label.textContent!.trim())).toEqual(['2 min', '45 sec'])
    await next(app)
    await startTime(app, 'Start 30 min')
    await next(app)
    expect(listedNames(app)).toEqual(['Step 2, 45 sec', 'Step 2, 2 min', 'Step 3'])
  })

  it('is called by the one ingredient its step links, and tells two steps with the same words apart', async () => {
    const twice: RecipeDetail = {
      ...supper,
      stepGroups: [
        {
          id: 's1',
          name: null,
          steps: [
            { id: 'a', text: 'Simmer the lentils for 20 minutes.', links: [{ lineId: 'oil', start: 11, length: 7 }] },
            { id: 'b', text: 'Keep the lentils warm for 5 minutes.', links: [{ lineId: 'oil', start: 9, length: 7 }] },
          ],
        },
      ],
    }
    const app = await openCook('?step=1', twice)
    await startTime(app, 'Start 20 min')
    expect(findLarge(app, 'Lentils')).not.toBeNull()
    await next(app)
    await startTime(app, 'Start 5 min')
    expect(findLarge(app, 'Lentils, step 2')).not.toBeNull()
    expect(listedNames(app)).toEqual(['Lentils, step 1'])
  })

  it('still moves between steps with the arrow keys', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true }))
    await flushPromises()
    expect(heading(app)).toBe('Step 4 of 6')
  })

  it('stays listed while how it was is asked', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    await next(app, 3)
    app.button('Finish').click()
    await flushPromises()
    expect(listedNames(app)).toEqual(['Step 3'])
  })
})

describe('pause, resume, one more minute and cancel', () => {
  it('pauses where it is and carries on from there, and the row says Paused', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    await advanceTime(60_000)
    await tap(app, 'Pause Step 3 timer')
    expect(readClockOf(app, 'Step 3')).toBe('29:00')
    await advanceTime(120_000)
    expect(readClockOf(app, 'Step 3')).toBe('29:00')
    expect(findAllRows(app)[0]!.getAttribute('data-timer-state')).toBe('paused')
    await next(app)
    expect(app.root.querySelector('[data-timer-tray]')!.textContent).toContain('Paused')
    await tap(app, 'Step 3, go to step 3')
    await tap(app, 'Resume Step 3 timer')
    await advanceTime(30_000)
    expectClockNear(app, 'Step 3', '28:30')
  })

  it('adds a minute to a running and to a paused timer', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    await tap(app, '+1 min, Step 3 timer')
    expect(readClockOf(app, 'Step 3')).toBe('31:00')
    await tap(app, 'Pause Step 3 timer')
    await tap(app, '+1 min, Step 3 timer')
    expect(readClockOf(app, 'Step 3')).toBe('32:00')
  })

  it('cancels, and focus goes to the button that comes back', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    await tap(app, 'Cancel Step 3 timer')
    expect(findAllRows(app)).toHaveLength(0)
    expect(sessionStorage.getItem(timersKey)).toBeNull()
    expect(document.activeElement).toBe(findTimeButtons(app)[0])
  })
})

describe('when a timer ends', () => {
  const startShort = async (app: Mounted) => {
    await startTime(app, 'Start 45 sec')
  }
  const findSound = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-timer-sound]')

  it('says it is done in a row and keeps saying it, announces assertively, sounds and vibrates', async () => {
    const app = await openCook('?step=2')
    await startShort(app)
    expect(audio.contexts).toBe(1)
    await advanceTime(46_000)
    const row = findAllRows(app)[0]!
    expect(row.getAttribute('data-timer-state')).toBe('done')
    expect(row.closest('[data-timer-tray]')).not.toBeNull()
    expect(row.textContent).toContain('Step 2 is done')
    expect(findTimeButtons(app).map((button) => button.textContent!.trim())).toContain('Start 45 sec')
    expect(spokenAnnouncement(app)).toBe('Step 2 timer is done')
    expect(app.root.querySelector('[data-timer-announcement]')!.getAttribute('aria-live')).toBe('assertive')
    expect(audio.starts).toBeGreaterThanOrEqual(2)
    expect(navigator.vibrate).toHaveBeenCalledTimes(1)
    await advanceTime(120_000)
    expect(findAllRows(app)[0]!.getAttribute('data-timer-state')).toBe('done')
    await next(app)
    expect(findAllRows(app)[0]!.getAttribute('data-timer-state')).toBe('done')
  })

  it('stops the beeping after ten seconds', async () => {
    const app = await openCook('?step=2')
    await startShort(app)
    await advanceTime(46_000)
    expect(audio.starts).toBeGreaterThan(0)
    await advanceTime(12_000)
    const after = audio.starts
    await advanceTime(5_000)
    expect(audio.starts).toBe(after)
  })

  it('runs for one more minute with no sound on +1 min', async () => {
    const app = await openCook('?step=2')
    await startShort(app)
    await advanceTime(46_000)
    await tap(app, '+1 min, Step 2 timer')
    const after = audio.starts
    expect(readClockOf(app, 'Step 2')).toBe('1:00')
    await advanceTime(5_000)
    expect(audio.starts).toBe(after)
  })

  it('starts anew from the step when the done one is still listed', async () => {
    const app = await openCook('?step=2')
    await startShort(app)
    await advanceTime(46_000)
    await startShort(app)
    expect(findAllRows(app)).toHaveLength(1)
    expect(readClockOf(app, 'Step 2')).toBe('0:45')
  })

  it('stops the beeping on OK and removes the row', async () => {
    const app = await openCook('?step=2')
    await startShort(app)
    await advanceTime(46_000)
    await tap(app, 'OK, Step 2 timer')
    const after = audio.starts
    await advanceTime(5_000)
    expect(audio.starts).toBe(after)
    expect(app.root.querySelector('[data-timer-tray]')).toBeNull()
  })

  it('does not sound when sound is off, but still says so on screen', async () => {
    const app = await openCook('?step=2')
    expect(findSound(app)).toBeNull()
    await startShort(app)
    expect(findSound(app)!.getAttribute('aria-label')).toBe('Timer sound')
    expect(findSound(app)!.getAttribute('aria-pressed')).toBe('true')
    findSound(app)!.click()
    await flushPromises()
    expect(findSound(app)!.getAttribute('aria-pressed')).toBe('false')
    expect(localStorage.getItem('kf-cook-sound')).toBe('off')
    await advanceTime(46_000)
    expect(audio.starts).toBe(0)
    expect(findAllRows(app)[0]!.getAttribute('data-timer-state')).toBe('done')
  })

  it('remembers that sound is off', async () => {
    localStorage.setItem('kf-cook-sound', 'off')
    const app = await openCook('?step=2')
    await startShort(app)
    expect(findSound(app)!.getAttribute('aria-pressed')).toBe('false')
  })

  it('creates and resumes the audio inside the tap that starts a timer', async () => {
    audio.state = 'suspended'
    const app = await openCook('?step=2')
    expect(audio.contexts).toBe(0)
    await startShort(app)
    expect(audio.contexts).toBe(1)
    expect(audio.resumes).toBe(1)
  })

  it('carries on where audio is missing', async () => {
    vi.stubGlobal('AudioContext', undefined)
    const app = await openCook('?step=2')
    await startShort(app)
    await advanceTime(46_000)
    expect(findAllRows(app)[0]!.getAttribute('data-timer-state')).toBe('done')
  })

  it('carries on where the audio throws', async () => {
    vi.stubGlobal(
      'AudioContext',
      class {
        constructor() {
          throw new Error('blocked')
        }
      },
    )
    const app = await openCook('?step=2')
    await startShort(app)
    await advanceTime(46_000)
    expect(findAllRows(app)[0]!.getAttribute('data-timer-state')).toBe('done')
  })
})

describe('while the page is hidden', () => {
  it('shows five minutes less on return', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    setVisibility('hidden')
    vi.setSystemTime(Date.now() + 5 * 60_000)
    await advanceTime(3000)
    setVisibility('visible')
    await flushPromises()
    expectClockNear(app, 'Step 3', '24:57')
  })

  it('shows a timer that ended meanwhile as done, with how long ago, and sounds once', async () => {
    const app = await openCook('?step=2')
    await startTime(app, 'Start 2 min')
    setVisibility('hidden')
    vi.setSystemTime(Date.now() + 5 * 60_000)
    await advanceTime(3000)
    expect(audio.starts).toBe(0)
    setVisibility('visible')
    await flushPromises()
    const row = findAllRows(app)[0]!
    expect(row.getAttribute('data-timer-state')).toBe('done')
    expect(row.querySelector('[data-timer-ago]')!.textContent).toBe('ended 3 min ago')
    expect(audio.starts).toBe(2)
    expect(spokenAnnouncement(app)).toBe('Step 2 timer is done')
  })
})

describe('leaving and coming back', () => {
  it('keeps the timers, with the right time left, when cook mode is opened again', async () => {
    const first = await openCook('?step=3')
    await startTime(first, 'Start 30 min')
    first.unmount()
    mounted.pop()
    vi.setSystemTime(Date.now() + 90_000)
    const again = await openCook()
    expect(rowNames(again)).toEqual(['Step 3'])
    expectClockNear(again, 'Step 3', '28:30')
  })

  it('keeps a paused timer paused', async () => {
    const first = await openCook('?step=3')
    await startTime(first, 'Start 30 min')
    await tap(first, 'Pause Step 3 timer')
    first.unmount()
    mounted.pop()
    vi.setSystemTime(Date.now() + 600_000)
    const again = await openCook()
    expect(readClockOf(again, 'Step 3')).toBe('30:00')
    expect(findAllRows(again)[0]!.getAttribute('data-timer-state')).toBe('paused')
  })

  it('keeps them in session storage, not local storage', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    expect(sessionStorage.getItem(timersKey)).toContain('"seconds":1800')
    expect(Object.keys(localStorage).some((key) => key.startsWith('kf-cook-timers'))).toBe(false)
  })

  it('drops timers saved for another version of the recipe', async () => {
    sessionStorage.setItem(
      timersKey,
      JSON.stringify({
        version: 9,
        timers: [{ step: 3, start: 11, length: 10, seconds: 1800, state: 'running', endsAt: Date.now() + 60_000, leftMs: 0 }],
      }),
    )
    const app = await openCook()
    expect(app.root.querySelector('[data-timer-tray]')).toBeNull()
    expect(sessionStorage.getItem(timersKey)).toBeNull()
  })

  it('keeps running timers when cook mode is closed, and does not sound outside it', async () => {
    const app = await openCook('?step=3')
    await startTime(app, 'Start 30 min')
    byLabel(app, 'Close cook mode').click()
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
    expect(sessionStorage.getItem(timersKey)).toContain('"state":"running"')
    expect(audio.starts).toBe(0)
  })

})

describe('timers on the recipe page', () => {
  const findStepButtons = (app: Mounted) => [...app.root.querySelectorAll<HTMLButtonElement>('[data-step-timer]')]
  const findTray = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-timer-tray]')

  async function openRecipePage() {
    const app = await openCook()
    stubViewport(1360)
    stubContainerWidth(1120)
    await app.router.push(`/recipes/${soupId}`)
    await vi.waitFor(() => expect(findStepButtons(app).length).toBeGreaterThan(0))
    return app
  }

  it('starts a timer from a step, which lists it at the foot and shows the time left on the button', async () => {
    const app = await openRecipePage()
    const button = app.root.querySelector<HTMLButtonElement>('[data-step="3"] [data-step-timer]')!
    expect(readText(button)).toBe('Start 30 min')
    expect(findTray(app)).toBeNull()

    button.click()

    await vi.waitFor(() => expect(findTray(app)).not.toBeNull())
    expect(readText(button)).toBe('30:00')
    button.click()
    await vi.waitFor(() => expect(document.activeElement?.hasAttribute('data-timer-id')).toBe(true))
    expect(app.root.querySelectorAll('[data-timer-id]')).toHaveLength(1)
  })

  it('has the same timer in cook mode, and after the page is opened again', async () => {
    const app = await openRecipePage()
    app.root.querySelector<HTMLButtonElement>('[data-step="3"] [data-step-timer]')!.click()
    await vi.waitFor(() => expect(findTray(app)).not.toBeNull())

    await app.router.push(`/recipes/${soupId}/cook?step=3`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-timer-id]')).not.toBeNull())
    await app.router.push(`/recipes/${soupId}`)

    await vi.waitFor(() => expect(findTray(app)).not.toBeNull())
    expect(readText(app.root.querySelector('[data-step="3"] [data-step-timer]'))).toMatch(/^(30:00|29:5\d)$/)
  })

  it('has no timer button on a step without a time', async () => {
    const app = await openRecipePage()

    const steps = [...app.root.querySelectorAll('[data-step]')]
    expect(steps.some((step) => !step.querySelector('[data-step-timer]'))).toBe(true)
  })
})
