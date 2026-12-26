import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { readScaleWords } from '@/test/recipeToolbar'
import { household, householdId, linkedSoup, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { findDialog, findRequests, readText } from '@/test/queries'
import { setVisibility } from '@/test/pageVisibility'

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`
const buildAnswerRoutes = (detail: RecipeDetail = linkedSoup) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [recipePath]: () => Response.json(detail),
})

const cookPath = (query = '') => `/recipes/${soupId}/cook${query}`

const mounted: { unmount: () => void }[] = []

async function openCook(query = '?step=1', detail: RecipeDetail = linkedSoup, table: Record<string, () => Response> = buildAnswerRoutes(detail), width = 390) {
  stubViewport(width)
  stubContainerWidth(width)
  const app = await mountRoutedApp(cookPath(query), table, true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-cook-mode], h1')).not.toBeNull())
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return track(app)
}

function track<T extends { unmount: () => void }>(app: T) {
  mounted.push(app)
  return app
}

type Mounted = Awaited<ReturnType<typeof openCook>>

const heading = (app: Mounted) => app.root.querySelector('[data-cook-heading]')!.textContent!.trim()
const text = (app: Mounted) => app.root.querySelector('[data-cook-text]')!.textContent!.replace(/\s+/g, ' ').trim()
const press = async (key: string, init: KeyboardEventInit = {}) => {
  document.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init }))
  await flushPromises()
}
const click = async (app: Mounted, label: string) => {
  app.button(label).click()
  await flushPromises()
}
const readStepIngredients = (app: Mounted) =>
  [...app.root.querySelectorAll('[data-step-ingredient]')].map((li) => [
    li.querySelector('[data-amount]')!.textContent!.trim(),
    li.querySelector('[data-name]')!.textContent!.trim(),
  ])
const named = (label: string) => document.body.querySelector<HTMLElement>(`[aria-label="${label}"]`)!
const clickNamed = async (label: string) => {
  expect(named(label), label).not.toBeNull()
  named(label).click()
  await flushPromises()
}
const scaleButton = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-scale-button]')!
const shownServings = () => readText(document.body.querySelector('[data-servings-shown]'))
const openScale = async (app: Mounted) => {
  scaleButton(app).click()
  await flushPromises()
}
const chooseIn = async (group: string, label: string) => {
  const radio = [...document.body.querySelectorAll<HTMLElement>(`[role="radiogroup"][aria-label="${group}"] [role="radio"]`)].find(
    (r) => r.closest('label')?.textContent?.trim() === label,
  )
  radio!.click()
  await flushPromises()
}
const chooseScale = (label: string) => chooseIn('Scale', label)
const inStep = (app: Mounted) => [...app.root.querySelectorAll('[data-cook-ingredient][data-in-step]')].map((li) => readText(li))
const startCooking = (app: Mounted) => click(app, 'Start cooking')
const announced = (app: Mounted) => app.root.querySelector('[data-cook-announcement]')!.textContent!.trim()
const setView = (scale: string, units = 'us') => localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify({ scale, units }))

function swipe(app: Mounted, from: [number, number], to: [number, number]) {
  const area = app.root.querySelector('[data-cook-step-area]')!
  const makeTouch = ([clientX, clientY]: [number, number]) => ({ clientX, clientY })
  const start = new Event('touchstart', { bubbles: true })
  Object.assign(start, { touches: [makeTouch(from)], changedTouches: [makeTouch(from)] })
  const end = new Event('touchend', { bubbles: true })
  Object.assign(end, { touches: [], changedTouches: [makeTouch(to)] })
  area.dispatchEvent(start)
  area.dispatchEvent(end)
  return flushPromises()
}

function fakeWakeLock() {
  const sentinels: { released: boolean; release: () => Promise<void> }[] = []
  const request = vi.fn(async () => {
    const sentinel = {
      released: false,
      release: async () => {
        sentinel.released = true
      },
    }
    sentinels.push(sentinel)
    return sentinel
  })
  Object.defineProperty(navigator, 'wakeLock', { configurable: true, value: { request } })
  return { request, held: () => sentinels.filter((s) => !s.released).length, sentinels }
}

const fourSteps: RecipeDetail = {
  ...linkedSoup,
  stepGroups: [
    ...linkedSoup.stepGroups,
    { id: 's3', name: 'To finish', steps: [{ id: 'd', text: 'Stir in the parsley.', links: [] }] },
  ],
}

beforeEach(async () => {
  localStorage.clear()
  sessionStorage.clear()
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  setVisibility('visible')
  delete (navigator as { wakeLock?: unknown }).wakeLock
})

describe('the Cook button', () => {
  it('opens cook mode from the recipe page', async () => {
    stubViewport(390)
    stubContainerWidth(390)
    const app = track(await mountRoutedApp(`/recipes/${soupId}`, buildAnswerRoutes(), true))
    await vi.waitFor(() => expect(app.root.querySelector('main h1')?.textContent).toBe('Lentil soup'))
    const cookLink = [...app.root.querySelectorAll<HTMLAnchorElement>('main a')].find((a) => a.textContent?.trim() === 'Start cooking')!
    expect(cookLink.getAttribute('href')).toBe(cookPath())
  })

  it('is not offered for a recipe with no steps', async () => {
    stubViewport(390)
    stubContainerWidth(390)
    const noSteps = { ...soup, stepGroups: [{ id: 's1', name: null, steps: [] }] }
    const app = track(await mountRoutedApp(`/recipes/${soupId}`, buildAnswerRoutes(noSteps), true))
    await vi.waitFor(() => expect(app.root.querySelector('main h1')?.textContent).toBe('Lentil soup'))
    expect([...app.root.querySelectorAll('main a')].some((a) => a.textContent?.trim() === 'Cook')).toBe(false)
  })

  it('says there is nothing to cook when the address is opened for a recipe with no steps', async () => {
    const noSteps = { ...soup, stepGroups: [] }
    const app = await openCook('', noSteps)
    expect(app.root.textContent).toContain('Nothing to cook yet')
    expect(app.root.textContent).not.toContain('This recipe has no steps.')
    expect(app.root.querySelector('[data-cook-mode]')).toBeNull()
  })
})

describe('cook mode', () => {
  it('shows step 1 of the steps counted across groups, with none of the app navigation', async () => {
    const app = await openCook()
    expect(heading(app)).toBe('Step 1 of 3')
    expect(text(app)).toContain('Warm the oil')
    expect(app.root.querySelector('nav[aria-label="Main"]')).toBeNull()
    expect(app.root.querySelector('[data-cook-group]')?.textContent).toBe('Cook')
  })

  it('goes to the next and the previous step, numbered across groups, and names the group only when it has one', async () => {
    const app = await openCook()
    await click(app, 'Next')
    await click(app, 'Next')
    expect(heading(app)).toBe('Step 3 of 3')
    expect(text(app)).toBe('Serve hot.')
    expect(app.root.querySelector('[data-cook-group]')).toBeNull()
    await click(app, 'Back')
    expect(heading(app)).toBe('Step 2 of 3')
  })

  it('goes to Get ready with Back on the first step, and makes Next into Finish on the last', async () => {
    const app = await openCook()
    await click(app, 'Back')
    expect(heading(app)).toBe('Lentil soup')
    await startCooking(app)
    await click(app, 'Next')
    await click(app, 'Next')
    expect(app.button('Next')).toBeUndefined()
    await click(app, 'Finish')
    expect(heading(app)).toBe('How was it?')
  })

  it('reports progress with an accessible name and value', async () => {
    const app = await openCook()
    await click(app, 'Next')
    const bar = app.root.querySelector('[role="progressbar"]')!
    expect([...bar.children].map((part) => part.hasAttribute('data-reached'))).toEqual([true, true, false])
    expect(bar.getAttribute('aria-label')).toBe('Progress through the steps')
    expect(bar.getAttribute('aria-valuenow')).toBe('2')
    expect(bar.getAttribute('aria-valuemax')).toBe('3')
    expect(bar.getAttribute('aria-valuetext')).toBe('Step 2 of 3')
  })

  it('moves with the arrow keys and the page keys, Get ready counted, and finishes with none of them', async () => {
    const app = await openCook()
    await press('ArrowLeft')
    expect(heading(app)).toBe('Lentil soup')
    await press('ArrowLeft')
    await press('ArrowRight')
    expect(heading(app)).toBe('Step 1 of 3')
    await press('PageDown')
    await press('PageDown')
    expect(heading(app)).toBe('Step 3 of 3')
    await press('ArrowRight')
    expect(heading(app)).toBe('Step 3 of 3')
    await press('PageUp')
    expect(heading(app)).toBe('Step 2 of 3')
  })

  it('moves focus to the step heading and announces the step politely when it changes', async () => {
    const app = await openCook()
    await click(app, 'Next')
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-cook-heading]')))
    const live = app.root.querySelector('[data-cook-announcement]')!
    expect(live.getAttribute('role')).toBe('status')
    expect(live.getAttribute('aria-live')).toBe('polite')
    expect(live.textContent).toBe('Step 2 of 3')
  })

  it('makes both main buttons at least 56 px tall', async () => {
    const app = await openCook()
    for (const label of ['Back', 'Next']) expect(app.button(label).className).toContain('min-h-14!')
  })

  it('has no animation class when the person prefers reduced motion', async () => {
    stubViewport(390)
    stubContainerWidth(390)
    const real = window.matchMedia
    vi.stubGlobal('matchMedia', (query: string) =>
      query.includes('prefers-reduced-motion')
        ? { matches: true, media: query, addEventListener() {}, removeEventListener() {} }
        : real(query),
    )
    const app = track(await mountRoutedApp(cookPath(), buildAnswerRoutes(), true))
    await vi.waitFor(() => expect(app.root.querySelector('[data-cook-mode]')).not.toBeNull())
    expect(app.root.querySelector('[data-cook-mode]')!.getAttribute('data-motion')).toBe('reduced')
    expect(app.root.querySelector('.kf-cook-in')).toBeNull()
  })

  it('uses the night tokens whatever the app theme, in its own scope', async () => {
    const app = await openCook()
    expect(app.root.querySelector('[data-cook-mode]')!.classList.contains('kf-night')).toBe(true)
    expect(document.documentElement.classList.contains('dark')).toBe(false)
  })
})

describe('swiping', () => {
  it('goes next on a deliberate swipe to the left and back on one to the right', async () => {
    const app = await openCook()
    await swipe(app, [300, 300], [200, 310])
    expect(heading(app)).toBe('Step 2 of 3')
    await swipe(app, [100, 300], [200, 290])
    expect(heading(app)).toBe('Step 1 of 3')
  })

  it('does nothing for a short drag or a mostly vertical one', async () => {
    const app = await openCook()
    await swipe(app, [300, 300], [260, 300])
    await swipe(app, [300, 300], [200, 500])
    await swipe(app, [300, 300], [241, 300])
    expect(heading(app)).toBe('Step 1 of 3')
    await swipe(app, [300, 300], [240, 300])
    expect(heading(app)).toBe('Step 2 of 3')
  })
})

describe('the ingredients of a step', () => {
  it('lists the linked lines with their amounts, and marks the mention in bold with no amount in the text', async () => {
    const app = await openCook()
    expect(readStepIngredients(app)).toEqual([['1 tbsp', 'olive oil']])
    expect(text(app)).toBe('Warm the oil.')
    expect(app.root.querySelector('strong[data-step-link]')!.textContent).toBe('oil')
  })

  it('scales the amounts by the factor chosen on the recipe page', async () => {
    setView('2')
    const app = await openCook('?step=2')
    expect(readStepIngredients(app)).toEqual([
      ['1 to 2 tsp', 'chilli flakes'],
      ['⅔ cup', 'flour, sifted'],
    ])
  })

  it('uses the units chosen on the recipe page', async () => {
    setView('2', 'metric')
    const app = await openCook()
    expect(readStepIngredients(app)).toEqual([['30 mL', 'olive oil']])
  })

  it('shows no list and no empty heading for a step with no linked ingredients', async () => {
    const app = await openCook('?step=3')
    expect(app.root.querySelector('[data-step-ingredients]')).toBeNull()
    expect(app.root.querySelector('[data-step-ingredient]')).toBeNull()
  })

  it('makes them stand out in the column on a wide screen, with no list under the step, and scrolls to the first', async () => {
    const scrolled = vi.fn()
    Object.defineProperty(HTMLElement.prototype, 'scrollIntoView', { configurable: true, value: scrolled })
    const app = await openCook('?step=1', linkedSoup, buildAnswerRoutes(), 1280)

    await click(app, 'Next')

    expect(inStep(app)).toEqual(['⅓ cup flour, sifted', '½ to 1 tsp chilli flakes'])
    expect(app.root.querySelector('[data-step-ingredients]')).toBeNull()
    await vi.waitFor(() => expect(scrolled.mock.contexts.at(-1)).toBe(app.root.querySelector('[data-cook-ingredient][data-in-step]')))
    delete (HTMLElement.prototype as { scrollIntoView?: unknown }).scrollIntoView
  })

  it('says what comes next at the foot, but not on the last step', async () => {
    const app = await openCook()
    expect(readText(app.root.querySelector('[data-next-line]'))).toBe('Then add chilli and flour')
    await click(app, 'Next')
    await click(app, 'Next')
    expect(app.root.querySelector('[data-next-line]')).toBeNull()
  })
})

describe('Get ready', () => {
  const fitPath = `GET /api/households/${householdId}/pantry/recipes/${soupId}`
  const fit = () => Response.json({ stocked: true, missing: ['Lemongrass', 'Small eggplant'], substituted: [], unrecognised: 0, useSoon: [], lines: [] })

  it('is where cook mode opens, with no step in the address, and leads to step 1', async () => {
    const app = await openCook('')
    expect(heading(app)).toBe('Lentil soup')
    expect(app.where().query.step).toBeUndefined()
    expect(app.root.querySelector('[role="progressbar"]')).toBeNull()
    expect([...app.root.querySelectorAll('[data-cook-ingredient]')]).toHaveLength(6)
    expect(app.root.textContent).toContain('Get these out')
    await startCooking(app)
    expect(heading(app)).toBe('Step 1 of 3')
    await vi.waitFor(() => expect(app.where().query.step).toBe('1'))
    await click(app, 'Back')
    await vi.waitFor(() => expect(app.where().query.step).toBeUndefined())
  })

  it('names the foods the pantry says to buy', async () => {
    const app = await openCook('', linkedSoup, { ...buildAnswerRoutes(), [fitPath]: fit })
    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-not-in-house]'))).toBe('Not in the house: lemongrass and small eggplant.'))
  })

  it('has the note from last time, and no pantry line with no connection', async () => {
    const cooked = { ...linkedSoup, cookLog: { lastCookedOn: '2026-12-17', timesCooked: 1, verdicts: [], lastNote: { text: 'Less salt.', cookedOn: '2026-12-17' } } } as RecipeDetail
    const app = await openCook('', cooked, buildAnswerRoutes(cooked))
    expect(app.root.querySelector('[data-last-note]')!.textContent).toContain('Less salt.')
    expect(app.root.querySelector('[data-not-in-house]')).toBeNull()
  })

  it('tells a wide screen to tick things off in the column', async () => {
    const app = await openCook('', linkedSoup, buildAnswerRoutes(), 1280)
    expect(app.root.textContent).toContain('Tick things off as you get them out.')
    expect(app.root.textContent).not.toContain('Get these out')
  })
})

describe('all the ingredients', () => {
  const panel = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  const findAllBoxes = () => [...document.body.querySelectorAll<HTMLElement>('[data-cook-ingredient] [role="checkbox"]')]
  const open = async () => {
    named('All ingredients').focus()
    await clickNamed('All ingredients')
    await vi.waitFor(() => expect(panel()).not.toBeNull())
  }

  it('opens a grouped list with scaled amounts, inside the night scope', async () => {
    setView('2')
    await openCook()
    await open()
    expect(panel()!.closest('.kf-night')).not.toBeNull()
    expect([...panel()!.querySelectorAll('h3')].map((h) => h.textContent?.trim())).toEqual(['Soup', 'Finish'])
    expect(findAllBoxes()).toHaveLength(6)
    expect(panel()!.textContent).toContain('⅔ cup flour, sifted')
    expect(panel()!.textContent).toContain('2 tbsp olive oil')
  })

  it('keeps the ticks across step changes and returns focus to its button when closed', async () => {
    const app = await openCook()
    await open()
    findAllBoxes()[1]!.click()
    await flushPromises()
    expect(findAllBoxes()[1]!.getAttribute('aria-checked')).toBe('true')
    await press('Escape')
    await vi.waitFor(() => expect(panel()).toBeNull())
    expect(app.where().path).toBe(cookPath())
    await vi.waitFor(() => expect(document.activeElement).toBe(named('All ingredients')))
    await click(app, 'Next')
    await open()
    expect(findAllBoxes()[1]!.getAttribute('aria-checked')).toBe('true')
    expect(findAllBoxes()[0]!.getAttribute('aria-checked')).toBe('false')
  })

  it('does not change step on the arrow keys while the panel is open', async () => {
    const app = await openCook()
    await open()
    await press('ArrowRight')
    expect(heading(app)).toBe('Step 1 of 3')
  })
})

describe('keeping the screen on', () => {
  it('takes a wake lock, takes it again when the page is visible again and lets go on leaving', async () => {
    const lock = fakeWakeLock()
    const app = await openCook()
    expect(lock.request).toHaveBeenCalledWith('screen')
    expect(lock.held()).toBe(1)

    lock.sentinels[0]!.released = true
    setVisibility('hidden')
    setVisibility('visible')
    await flushPromises()
    expect(lock.request).toHaveBeenCalledTimes(2)
    expect(lock.held()).toBe(1)

    await app.router.push('/recipes')
    await flushPromises()
    expect(lock.held()).toBe(0)
  })

  it('says once, quietly, that the screen may sleep where the browser has no wake lock', async () => {
    const app = await openCook('')
    expect(app.root.querySelector('[data-wake-note]')!.textContent).toBe('This browser may let the screen sleep.')
    expect(app.root.querySelector('[role="alert"]')).toBeNull()
  })

  it('says the same where the browser refuses the request', async () => {
    Object.defineProperty(navigator, 'wakeLock', {
      configurable: true,
      value: { request: vi.fn(async () => Promise.reject(new DOMException('no', 'NotAllowedError'))) },
    })
    const app = await openCook()
    await vi.waitFor(() => expect(app.root.querySelector('[data-wake-note]')).not.toBeNull())
    expect(heading(app)).toBe('Step 1 of 3')
  })

  it('says nothing when the lock is held', async () => {
    fakeWakeLock()
    const app = await openCook()
    expect(app.root.querySelector('[data-wake-note]')).toBeNull()
  })
})

describe('where you are', () => {
  it('keeps the step in the address, replacing the entry so Back leaves in one press', async () => {
    const app = await openCook()
    await click(app, 'Next')
    await vi.waitFor(() => expect(app.where().query.step).toBe('2'))
    const length = history.length
    await click(app, 'Next')
    await vi.waitFor(() => expect(app.where().query.step).toBe('3'))
    expect(history.length).toBe(length)
  })

  it('opens at the step a link names', async () => {
    const app = await openCook('?step=3')
    expect(heading(app)).toBe('Step 3 of 3')
  })

  it.each(['0', '4', '-1', 'abc', '2.5'])('falls back to step 1 for ?step=%s', async (value) => {
    const app = await openCook(`?step=${value}`)
    expect(heading(app)).toBe('Step 1 of 3')
    await vi.waitFor(() => expect(app.where().query.step).toBe('1'))
  })

  it('resumes at the step kept for this session and puts it in the address', async () => {
    const first = await openCook()
    await click(first, 'Next')
    await click(first, 'Next')
    first.unmount()
    const again = await openCook('')
    expect(heading(again)).toBe('Step 3 of 3')
    await vi.waitFor(() => expect(again.where().query.step).toBe('3'))
  })

  it('prefers the step in the address to the kept one', async () => {
    sessionStorage.setItem(`kf-cook:${soupId}`, JSON.stringify({ version: 1, step: 3, ticked: [] }))
    const app = await openCook('?step=2')
    expect(heading(app)).toBe('Step 2 of 3')
  })

  it('starts again at Get ready when the kept place was saved for another version of the recipe', async () => {
    sessionStorage.setItem(`kf-cook:${soupId}`, JSON.stringify({ version: 7, step: 3, ticked: ['oil'] }))
    const app = await openCook('')
    expect(heading(app)).toBe('Lentil soup')
  })

  it('keeps it in session storage, not local storage', async () => {
    const app = await openCook()
    await click(app, 'Next')
    expect(sessionStorage.getItem(`kf-cook:${soupId}`)).toContain('"step":2')
    expect(Object.keys(localStorage).some((key) => key.startsWith('kf-cook'))).toBe(false)
  })

  it('keeps the place while asking how it was, where a reload opens the last step', async () => {
    const app = await openCook('?step=3')
    await click(app, 'Finish')
    expect(sessionStorage.getItem(`kf-cook:${soupId}`)).toContain('"step":3')
    expect(app.where().query.step).toBe('3')
  })

  it('keeps the ticks for the next visit of the session', async () => {
    const first = await openCook()
    await clickNamed('All ingredients')
    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).not.toBeNull())
    document.body.querySelector<HTMLElement>('[data-cook-ingredient] [role="checkbox"]')!.click()
    await flushPromises()
    first.unmount()
    await openCook()
    await clickNamed('All ingredients')
    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).not.toBeNull())
    expect(document.body.querySelector('[data-cook-ingredient] [role="checkbox"]')!.getAttribute('aria-checked')).toBe('true')
  })
})

describe('leaving', () => {
  it('has a Close control that returns to the recipe', async () => {
    await openCook('?step=2')
    expect(named('Close cook mode').getAttribute('href')).toBe(`/recipes/${soupId}`)
  })

  it('returns to the plan when it was opened from there', async () => {
    window.history.replaceState({ back: '/plan?week=2026-12-21' }, '')
    const app = await openCook('?step=2')
    window.history.replaceState(null, '')
    await press('Escape')
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/plan?week=2026-12-21'))
  })

  it('returns to the recipe on Escape when no panel is open', async () => {
    const app = await openCook()
    await press('Escape')
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
  })

  it('asks nothing and keeps the place so coming back resumes there', async () => {
    const app = await openCook('?step=3')
    await press('Escape')
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
    expect(sessionStorage.getItem(`kf-cook:${soupId}`)).toContain('"step":3')
  })
})

describe('when the recipe cannot be read', () => {
  it('says the recipe is not found, with a link back', async () => {
    const app = await openCook('', linkedSoup, {
      ...buildAnswerRoutes(),
      [recipePath]: () => makeProblemResponse(404, 'not-found', 'There is no such recipe.'),
    })
    expect(app.root.querySelector('h1')!.textContent).toBe('Recipe not found')
    expect(app.root.querySelector('[role="alert"]')).toBeNull()
    expect(app.root.textContent).not.toContain('There is no such recipe.')
    expect(app.root.textContent).not.toContain('Try again')
    const back = [...app.root.querySelectorAll<HTMLAnchorElement>('a')].find((a) => a.textContent?.includes('Back to recipes'))!
    expect(back.getAttribute('href')).toBe('/recipes')
  })

  it('offers to try again and a link back when the server fails', async () => {
    const app = await openCook('', linkedSoup, {
      ...buildAnswerRoutes(),
      [recipePath]: () => makeProblemResponse(500, 'server', 'Broken.'),
    })
    expect(app.root.querySelector('h1')!.textContent).toBe('Could not load the recipe')
    expect(app.button('Try again')).toBeDefined()
    expect([...app.root.querySelectorAll('a')].some((a) => a.getAttribute('href') === `/recipes/${soupId}`)).toBe(true)
  })
})

describe('offline', () => {
  it('opens from the copy kept on the device and reaches every step', async () => {
    const online = track(await mountRoutedApp(`/recipes/${soupId}`, buildAnswerRoutes(fourSteps), true))
    await vi.waitFor(() => expect(online.root.querySelector('main h1')?.textContent).toBe('Lentil soup'))
    online.unmount()

    const offline = await openCook('?step=1', fourSteps, {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
    })
    expect(heading(offline)).toBe('Step 1 of 4')
    expect(offline.root.querySelector('[data-offline-note]')).toBeNull()
    for (const step of [2, 3, 4]) {
      await click(offline, 'Next')
      expect(heading(offline)).toBe(`Step ${step} of 4`)
    }
    expect(text(offline)).toBe('Stir in the parsley.')
    expect(offline.root.querySelector('[data-cook-group]')!.textContent).toBe('To finish')
  })
})

describe('a step with no links in cook mode', () => {
  it('lists the ingredient found in it and marks its words', async () => {
    const app = await openCook('?step=1', soup)

    expect(app.root.querySelector('[data-cook-text] strong')!.textContent).toBe('oil')
    expect(readStepIngredients(app)).toEqual([['1 tbsp', 'olive oil']])
  })
})

describe('changing the scale in cook mode', () => {
  const yielding = { ...linkedSoup, yield: { amount: { numerator: 3, denominator: 1 }, amountTo: null, unit: 'servings' } } as RecipeDetail
  const timed: RecipeDetail = {
    ...linkedSoup,
    stepGroups: [
      { id: 's1', name: null, steps: [{ id: 'a', text: 'Warm the oil.', links: [{ lineId: 'oil', start: 9, length: 3 }] }] },
      { id: 's2', name: null, steps: [{ id: 'b', text: 'Simmer for 30 minutes.', links: [] }] },
    ],
  }
  const findAllBoxes = () => [...document.body.querySelectorAll<HTMLElement>('[data-cook-ingredient] [role="checkbox"]')]

  const openPanel = async () => {
    await clickNamed('All ingredients')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
  }

  it('opens in place from the button named for it, with no second panel', async () => {
    const app = await openCook('?step=1', linkedSoup, buildAnswerRoutes(), 1280)
    expect(shownServings()).toBe('1×')
    expect(scaleButton(app).getAttribute('aria-label')).toBe('Scale and units')
    expect(scaleButton(app).getAttribute('aria-expanded')).toBe('false')
    await openScale(app)
    expect(scaleButton(app).getAttribute('aria-expanded')).toBe('true')
    expect(findDialog()).toBeNull()
    expect(document.body.querySelector('[data-servings]')).toBeNull()
    expect(document.body.querySelectorAll('[role="radiogroup"][aria-label="Scale"] [role="radio"]')).toHaveLength(4)
    await chooseScale('2×')
    await chooseIn('Units', 'Metric')
    expect(announced(app)).toBe('Scale: 2×')
    expect(inStep(app)).toEqual([expect.stringContaining('30 mL')])
  })

  it('raises the servings by one from the column, and says what they are', async () => {
    const app = await openCook('?step=1', yielding, buildAnswerRoutes(yielding), 1280)
    expect(shownServings()).toBe('3 servings')
    await clickNamed('More servings')
    expect(shownServings()).toBe('4 servings')
    expect(announced(app)).toBe('Scale: 4 servings')
    expect(inStep(app)).toEqual([expect.stringContaining('1 tbsp + 1 tsp')])
  })

  it('keeps the step, the check-offs and a running timer, from the panel on a phone', async () => {
    const app = await openCook('?step=2', timed)
    app.root.querySelector<HTMLElement>('[data-time-button]')!.click()
    await flushPromises()
    await openPanel()
    findAllBoxes()[0]!.click()
    await flushPromises()
    await openScale(app.root.querySelector('[data-scale-button]') ? app : ({ root: document.body } as unknown as Mounted))
    await chooseScale('3×')
    await press('Escape')
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    expect(heading(app)).toBe('Step 2 of 2')
    expect(app.root.querySelector('[data-timer-state="running"]')).not.toBeNull()
    await openPanel()
    expect(findAllBoxes()[0]!.getAttribute('aria-checked')).toBe('true')
    expect(findDialog()!.textContent).toContain('3 tbsp olive oil')
  })

  it('is the scale last chosen when cook mode is opened again and on the recipe page', async () => {
    const first = await openCook('?step=1', linkedSoup, buildAnswerRoutes(), 1280)
    await openScale(first)
    await chooseScale('3×')
    first.unmount()
    mounted.splice(0)

    const again = await openCook()
    expect(readStepIngredients(again)).toEqual([['3 tbsp', 'olive oil']])
    expect(readStepIngredients(again)).toEqual([['3 tbsp', 'olive oil']])
    again.unmount()
    mounted.splice(0)

    const page = track(await mountRoutedApp(`/recipes/${soupId}`, buildAnswerRoutes(), true))
    await vi.waitFor(() => expect(page.root.querySelector('main h1')?.textContent).toBe('Lentil soup'))
    expect(readScaleWords(page.root)).toContain('3×')
  })

  it('works from the copy kept on the device with no connection', async () => {
    const online = track(await mountRoutedApp(`/recipes/${soupId}`, buildAnswerRoutes(), true))
    await vi.waitFor(() => expect(online.root.querySelector('main h1')?.textContent).toBe('Lentil soup'))
    online.unmount()
    mounted.splice(0)

    const offline = await openCook(
      '?step=1',
      linkedSoup,
      { 'GET /api/auth/me': () => Response.json(cook), 'GET /api/households': () => Response.json([household]) },
      1280,
    )
    await openScale(offline)
    await chooseScale('2×')
    expect(inStep(offline)).toEqual([expect.stringContaining('2 tbsp')])
  })
})

describe('how was it, and what is left', () => {
  const week = '2026-12-14'
  const mealId = '99999999-0000-4000-8000-000000000001'
  const logPath = `POST /api/households/${householdId}/recipes/${soupId}/cook-log`
  const sam = { id: 'sam', name: 'Sam', avoids: [] }
  const extra: Record<string, () => Response> = {
    [`GET /api/households/${householdId}/eaters`]: () => Response.json([sam]),
  }
  const requests = (app: Mounted) => findRequests(app, 'POST', logPath.slice('POST '.length))
  const save = (app: Mounted) => app.root.querySelector<HTMLButtonElement>('[data-cook-log-save]')!

  async function finishCooking(query = '', answer: () => Response = () => Response.json({ id: 'e' }), table: Record<string, () => Response> = {}) {
    const app = await openCook(`?step=3${query}`, linkedSoup, { ...buildAnswerRoutes(), ...extra, [logPath]: answer, ...table })
    await click(app, 'Finish')
    await vi.waitFor(() => expect(save(app).disabled).toBe(false))
    return app
  }

  const post = async (app: Mounted) => {
    save(app).click()
    await flushPromises()
  }

  it('asks who liked it and a note, and neither the date nor the scale', async () => {
    const app = await finishCooking('&scale=2')
    expect(heading(app)).toBe('How was it?')
    expect(app.root.textContent).toContain('Lentil soup, 2×')
    expect(app.root.querySelector('input[name="cooked-on"]')).toBeNull()
    expect(app.root.querySelector('input[name="cook-scale"]')).toBeNull()
    expect(announced(app)).toBe('How was it?')
  })

  it('records it for today at the scale cooked at, with the verdicts and note, answers the meal and leaves', async () => {
    const app = await finishCooking(`&scale=2&week=${week}&meal=${mealId}`)
    await clickNamed('Sam: Loved')
    app.type(app.root.querySelector<HTMLInputElement>('textarea[name="cook-note"]')!, 'Less salt.')

    await post(app)

    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
    const today = new Date().toLocaleDateString('en-CA')
    expect(await requests(app)[0]!.json()).toEqual({
      cookedOn: today,
      scale: { numerator: 2, denominator: 1 },
      note: 'Less salt.',
      verdicts: [{ eaterId: 'sam', verdict: 'Loved' }],
      plannedMeal: { week, mealId },
    })
    expect(app.where().query.meal).toBeUndefined()
    expect(sessionStorage.getItem(`kf-cook:${soupId}`)).toBeNull()
  })

  it('keeps the cook without the meal when the meal is gone', async () => {
    let answered = 0
    const app = await finishCooking(`&week=${week}&meal=${mealId}`, () =>
      answered++ === 0 ? makeProblemResponse(404, 'no-such-planned-meal', 'That meal is gone.') : Response.json({ id: 'e' }),
    )
    await post(app)
    await vi.waitFor(() => expect(requests(app)).toHaveLength(2))
    expect(await requests(app)[1]!.json()).not.toHaveProperty('plannedMeal')
  })

  it.each([
    ['a week that is not a Monday', `&week=2026-12-15&meal=${mealId}`],
    ['a meal that is not an id', `&week=${week}&meal=dinner`],
  ])('ignores %s', async (_, query) => {
    const app = await finishCooking(query)
    await post(app)
    await vi.waitFor(() => expect(requests(app)).toHaveLength(1))
    expect(await requests(app)[0]!.json()).not.toHaveProperty('plannedMeal')
  })

  it('records nothing on Later, and opens at Get ready next time', async () => {
    const app = await finishCooking()
    await click(app, 'Later')
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
    expect(requests(app)).toHaveLength(0)
    app.unmount()
    expect(heading(await openCook(''))).toBe('Lentil soup')
  })

  it('ignores Escape and the arrow keys', async () => {
    const app = await finishCooking()
    await press('Escape')
    await press('ArrowLeft')
    expect(heading(app)).toBe('How was it?')
    expect(app.where().path).toBe(cookPath())
  })

  it('has Save off with the reason with no connection, and Later still works', async () => {
    const app = await openCook('?step=3', linkedSoup, { ...buildAnswerRoutes(), ...extra })
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))
    await click(app, 'Finish')
    expect(app.root.textContent).toContain('Recording a cook needs a connection.')
    expect(save(app).disabled).toBe(true)
    expect(app.root.querySelector('[data-cook-log-form]')).toBeNull()

    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true)
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(app.root.querySelector('[data-verdict-eater]')).not.toBeNull())

    await click(app, 'Later')
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
  })

  it('goes on to ask what is left when the pantry has something to say, and Skip leaves', async () => {
    const rows = [{ stockId: 's', name: 'Lentils', locationName: 'Cupboard', before: { state: 'Have' }, after: { state: 'Low' }, estimate: false }]
    const app = await finishCooking('', undefined, { [`GET /api/households/${householdId}/pantry/recipes/${soupId}/use`]: () => Response.json({ rows }) })

    await post(app)

    await vi.waitFor(() => expect(heading(app)).toBe('What is left?'))
    expect(app.root.textContent).toContain('Changes your pantry.')
    expect(app.root.querySelectorAll('[data-pantry-use-row]')).toHaveLength(1)
    await click(app, 'Skip')
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
  })
})
