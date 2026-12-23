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
import { findDialog, findRequests } from '@/test/queries'
import { setVisibility } from '@/test/pageVisibility'

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`
const buildAnswerRoutes = (detail: RecipeDetail = linkedSoup) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [recipePath]: () => Response.json(detail),
})

const cookPath = (query = '') => `/recipes/${soupId}/cook${query}`

const mounted: { unmount: () => void }[] = []

async function openCook(query = '', detail: RecipeDetail = linkedSoup, table: Record<string, () => Response> = buildAnswerRoutes(detail)) {
  stubViewport(390)
  stubContainerWidth(390)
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
const scaleButton = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-scale-button]')!
const openScale = async (app: Mounted) => {
  scaleButton(app).focus()
  scaleButton(app).click()
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}
const chooseScale = async (label: string) => {
  const radio = [...findDialog()!.querySelectorAll<HTMLElement>('[role="radiogroup"][aria-label="Scale"] [role="radio"]')].find(
    (r) => r.closest('label')?.textContent?.trim() === label,
  )
  radio!.click()
  await flushPromises()
}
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

  it('disables Back on the first step and makes Next into Finish on the last, which returns to the recipe', async () => {
    const app = await openCook()
    expect(app.button('Back').disabled).toBe(true)
    await click(app, 'Next')
    await click(app, 'Next')
    expect(app.button('Next')).toBeUndefined()
    await click(app, 'Finish')
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
  })

  it('reports progress with an accessible name and value', async () => {
    const app = await openCook()
    await click(app, 'Next')
    const bar = app.root.querySelector('[role="progressbar"]')!
    expect(bar.getAttribute('aria-label')).toBe('Progress through the steps')
    expect(bar.getAttribute('aria-valuenow')).toBe('2')
    expect(bar.getAttribute('aria-valuemax')).toBe('3')
    expect(bar.getAttribute('aria-valuetext')).toBe('Step 2 of 3')
  })

  it('moves with the arrow keys and the page keys, and stays inside the steps', async () => {
    const app = await openCook()
    await press('ArrowLeft')
    expect(heading(app)).toBe('Step 1 of 3')
    await press('ArrowRight')
    expect(heading(app)).toBe('Step 2 of 3')
    await press('PageDown')
    expect(heading(app)).toBe('Step 3 of 3')
    await press('ArrowRight')
    expect(heading(app)).toBe('Step 3 of 3')
    await press('PageUp')
    expect(heading(app)).toBe('Step 2 of 3')
    await press('ArrowLeft')
    expect(heading(app)).toBe('Step 1 of 3')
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
  it('lists the linked lines with their amounts, and marks the mention with its amount inline', async () => {
    const app = await openCook()
    expect(readStepIngredients(app)).toEqual([['1 tbsp', 'olive oil']])
    expect(text(app)).toBe('Warm the oil (1 tbsp).')
    expect(app.root.querySelector('[data-step-link]')!.textContent).toBe('oil')
  })

  it('scales the amounts by the factor chosen on the recipe page', async () => {
    setView('2')
    const app = await openCook('?step=2')
    expect(readStepIngredients(app)).toEqual([
      ['1 to 2 tsp', 'chilli flakes'],
      ['⅔ cup', 'flour, sifted'],
    ])
    expect(text(app)).toBe('Add chilli (1 to 2 tsp) and flour (⅔ cup).')
    expect(scaleButton(app).textContent!.trim()).toBe('Scale: 2×')
  })

  it('uses the units chosen on the recipe page', async () => {
    setView('2', 'metric')
    const app = await openCook()
    expect(readStepIngredients(app)).toEqual([['30 mL', 'olive oil']])
  })

  it('names the servings on the scale button when the recipe has a yield', async () => {
    setView('3')
    const yielding = { ...linkedSoup, yield: { amount: { numerator: 3, denominator: 1 }, amountTo: null, unit: 'servings' } } as RecipeDetail
    const app = await openCook('', yielding)
    expect(scaleButton(app).textContent!.trim()).toBe('Scale: 9 servings')
  })

  it('shows no list and no empty heading for a step with no linked ingredients', async () => {
    const app = await openCook('?step=3')
    expect(app.root.querySelector('[data-step-ingredients]')).toBeNull()
    expect(app.root.querySelector('[data-step-ingredient]')).toBeNull()
  })
})

describe('all the ingredients', () => {
  const panel = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  const findAllBoxes = () => [...document.body.querySelectorAll<HTMLElement>('[data-cook-ingredient] [role="checkbox"]')]
  const open = async (app: Mounted) => {
    app.button('Ingredients').focus()
    await click(app, 'Ingredients')
    await vi.waitFor(() => expect(panel()).not.toBeNull())
  }

  it('opens a grouped list with scaled amounts, inside the night scope', async () => {
    setView('2')
    const app = await openCook()
    await open(app)
    expect(panel()!.closest('.kf-night')).not.toBeNull()
    expect([...panel()!.querySelectorAll('h3')].map((h) => h.textContent?.trim())).toEqual(['Soup', 'Finish'])
    expect(findAllBoxes()).toHaveLength(6)
    expect(panel()!.textContent).toContain('⅔ cup flour, sifted')
    expect(panel()!.textContent).toContain('2 tbsp olive oil')
  })

  it('keeps the ticks across step changes and returns focus to its button when closed', async () => {
    const app = await openCook()
    await open(app)
    findAllBoxes()[1]!.click()
    await flushPromises()
    expect(findAllBoxes()[1]!.getAttribute('aria-checked')).toBe('true')
    await press('Escape')
    await vi.waitFor(() => expect(panel()).toBeNull())
    expect(app.where().path).toBe(cookPath())
    await vi.waitFor(() => expect(document.activeElement).toBe(app.button('Ingredients')))
    await click(app, 'Next')
    await open(app)
    expect(findAllBoxes()[1]!.getAttribute('aria-checked')).toBe('true')
    expect(findAllBoxes()[0]!.getAttribute('aria-checked')).toBe('false')
  })

  it('does not change step on the arrow keys while the panel is open', async () => {
    const app = await openCook()
    await open(app)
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
    const app = await openCook()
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
    const again = await openCook()
    expect(heading(again)).toBe('Step 3 of 3')
    await vi.waitFor(() => expect(again.where().query.step).toBe('3'))
  })

  it('prefers the step in the address to the kept one', async () => {
    sessionStorage.setItem(`kf-cook:${soupId}`, JSON.stringify({ version: 1, step: 3, ticked: [] }))
    const app = await openCook('?step=2')
    expect(heading(app)).toBe('Step 2 of 3')
  })

  it('starts again at step 1 when the kept place was saved for another version of the recipe', async () => {
    sessionStorage.setItem(`kf-cook:${soupId}`, JSON.stringify({ version: 7, step: 3, ticked: ['oil'] }))
    const app = await openCook()
    expect(heading(app)).toBe('Step 1 of 3')
  })

  it('keeps it in session storage, not local storage', async () => {
    const app = await openCook()
    await click(app, 'Next')
    expect(sessionStorage.getItem(`kf-cook:${soupId}`)).toContain('"step":2')
    expect(Object.keys(localStorage).some((key) => key.startsWith('kf-cook'))).toBe(false)
  })

  it('clears what it kept when the cook finishes', async () => {
    const app = await openCook('?step=3')
    await click(app, 'Finish')
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
    expect(sessionStorage.getItem(`kf-cook:${soupId}`)).toBeNull()
  })

  it('keeps the ticks for the next visit of the session', async () => {
    const first = await openCook()
    first.button('Ingredients').focus()
    await click(first, 'Ingredients')
    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).not.toBeNull())
    document.body.querySelector<HTMLElement>('[data-cook-ingredient] [role="checkbox"]')!.click()
    await flushPromises()
    first.unmount()
    const again = await openCook()
    again.button('Ingredients').focus()
    await click(again, 'Ingredients')
    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).not.toBeNull())
    expect(document.body.querySelector('[data-cook-ingredient] [role="checkbox"]')!.getAttribute('aria-checked')).toBe('true')
  })
})

describe('leaving', () => {
  it('has a Close control that returns to the recipe', async () => {
    const app = await openCook('?step=2')
    const close = [...app.root.querySelectorAll<HTMLAnchorElement>('a')].find((a) => a.textContent?.trim() === 'Close')!
    expect(close.getAttribute('href')).toBe(`/recipes/${soupId}`)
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

    const offline = await openCook('', fourSteps, {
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

  it('opens a sheet from a labelled button inside the night scope, moves focus in and returns it on Escape', async () => {
    const app = await openCook()
    expect(scaleButton(app).textContent!.trim()).toBe('Scale: 1×')
    await openScale(app)
    expect(findDialog()!.closest('.kf-night')).not.toBeNull()
    await vi.waitFor(() => expect(findDialog()!.contains(document.activeElement)).toBe(true))
    await press('Escape')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(app.where().path).toBe(cookPath())
    await vi.waitFor(() => expect(document.activeElement).toBe(scaleButton(app)))
  })

  it('shows the new amounts in the step and in the whole list at once, and announces the change', async () => {
    const app = await openCook()
    await openScale(app)
    await chooseScale('2×')
    expect(readStepIngredients(app)).toEqual([['2 tbsp', 'olive oil']])
    expect(text(app)).toBe('Warm the oil (2 tbsp).')
    expect(scaleButton(app).textContent!.trim()).toBe('Scale: 2×')
    expect(announced(app)).toBe('Scale: 2×')
    await press('Escape')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    app.button('Ingredients').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.textContent).toContain('2 tbsp olive oil')
    expect(findDialog()!.textContent).toContain('⅔ cup flour, sifted')
  })

  it('scales by servings when the recipe has a yield', async () => {
    const app = await openCook('', yielding)
    await openScale(app)
    findDialog()!.querySelector<HTMLButtonElement>('[data-stepper-more]')!.click()
    await flushPromises()
    expect(scaleButton(app).textContent!.trim()).toBe('Scale: 4 servings')
    expect(readStepIngredients(app)).toEqual([['1 tbsp + 1 tsp', 'olive oil']])
  })

  it('offers only the factors when the recipe has no yield', async () => {
    const app = await openCook()
    await openScale(app)
    expect(findDialog()!.querySelector('[data-servings]')).toBeNull()
    expect(findDialog()!.querySelectorAll('[role="radiogroup"][aria-label="Scale"] [role="radio"]')).toHaveLength(4)
  })

  it('keeps the step, the check-offs and a running timer', async () => {
    const app = await openCook('?step=2', timed)
    app.root.querySelector<HTMLElement>('[data-time-button]')!.click()
    await flushPromises()
    app.button('Ingredients').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    findAllBoxes()[0]!.click()
    await flushPromises()
    await press('Escape')
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    await openScale(app)
    await chooseScale('3×')
    await press('Escape')
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    expect(heading(app)).toBe('Step 2 of 2')
    expect(app.root.querySelector('[data-timer-tray] [data-timer-state="running"]')).not.toBeNull()
    expect(app.root.querySelector('[data-time-button]')!.textContent).toContain('30 minutes')
    app.button('Ingredients').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findAllBoxes()[0]!.getAttribute('aria-checked')).toBe('true')
  })

  it('is the scale last chosen when cook mode is opened again and on the recipe page', async () => {
    const first = await openCook()
    await openScale(first)
    await chooseScale('3×')
    first.unmount()
    mounted.splice(0)

    const again = await openCook()
    expect(scaleButton(again).textContent!.trim()).toBe('Scale: 3×')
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

    const offline = await openCook('', linkedSoup, {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
    })
    await openScale(offline)
    await chooseScale('2×')
    expect(readStepIngredients(offline)).toEqual([['2 tbsp', 'olive oil']])
  })
})

describe('cooking a planned meal', () => {
  const week = '2026-12-14'
  const mealId = '99999999-0000-4000-8000-000000000001'
  const logPath = `POST /api/households/${householdId}/recipes/${soupId}/cook-log`
  const eaters = { [`GET /api/households/${householdId}/eaters`]: () => Response.json([]) }

  async function cookLast(query: string, answer: () => Response) {
    const app = await openCook(query, linkedSoup, {
      ...buildAnswerRoutes(),
      ...eaters,
      [logPath]: answer,
    })
    for (let at = 0; at < 10 && !app.root.querySelector('[data-cooked-this]'); at++) await press('ArrowRight')
    const post = async () => {
      app.root.querySelector<HTMLButtonElement>('[data-cooked-this]')!.click()
      await vi.waitFor(() => expect(findDialog()?.querySelector<HTMLButtonElement>('[data-cook-log-save]')?.disabled).toBe(false))
      findDialog()!.querySelector<HTMLButtonElement>('[data-cook-log-save]')!.click()
      await flushPromises()
    }
    return { app, post }
  }

  const requests = (app: Mounted) => findRequests(app, 'POST', logPath.slice('POST '.length))

  it('takes the scale from the address and answers the meal, after steps and a reload', async () => {
    const { app, post } = await cookLast(`?scale=2&week=${week}&meal=${mealId}`, () => Response.json({ id: 'e' }))
    expect(app.where().query).toEqual({ week, meal: mealId, step: app.where().query.step })

    await post()

    await vi.waitFor(() => expect(requests(app)).toHaveLength(1))
    expect(await requests(app)[0]!.json()).toMatchObject({ scale: { numerator: 2, denominator: 1 }, plannedMeal: { week, mealId } })
    await vi.waitFor(() => expect(app.where().query.meal).toBeUndefined())
  })

  it('keeps the cook without the meal when the meal is gone', async () => {
    let answered = 0
    const { app, post } = await cookLast(`?week=${week}&meal=${mealId}`, () =>
      answered++ === 0 ? makeProblemResponse(404, 'no-such-planned-meal', 'That meal is gone.') : Response.json({ id: 'e' }),
    )

    await post()

    await vi.waitFor(() => expect(requests(app)).toHaveLength(2))
    expect(await requests(app)[1]!.json()).not.toHaveProperty('plannedMeal')
  })

  it.each([
    ['a week that is not a Monday', `?week=2026-12-15&meal=${mealId}`],
    ['a meal that is not an id', `?week=${week}&meal=dinner`],
  ])('ignores %s', async (_, query) => {
    const { app, post } = await cookLast(query, () => Response.json({ id: 'e' }))

    await post()

    await vi.waitFor(() => expect(requests(app)).toHaveLength(1))
    expect(await requests(app)[0]!.json()).not.toHaveProperty('plannedMeal')
  })
})
