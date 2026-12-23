import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeListItem } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const makeRecipe = (id: string, title: string, tags: string[] = []): RecipeListItem => ({ id, title, createdAt: '2026-12-01T00:00:00Z', tags })
const list = [makeRecipe('a', 'Stew', ['dinner']), makeRecipe('b', 'Leek rice'), makeRecipe('c', 'Toast', ['dinner']), makeRecipe('d', 'Water')]
let fits: unknown

const buildAnswerRoutes = () => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: () => Response.json(list),
  [`GET ${base}/recipes/tags`]: () => Response.json([{ label: 'dinner', count: 2 }]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/pantry/recipes`]: () => Response.json(fits),
})

async function open(path: string) {
  const app = await mountRoutedApp(path, buildAnswerRoutes(), true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-list]')).not.toBeNull())
  return app
}
const titles = (root: HTMLElement) => [...root.querySelectorAll('[data-recipe-title]')].map((title) => title.textContent)
const words = (root: HTMLElement) => [...root.querySelectorAll('[data-fit-words]')].map((line) => line.textContent)
const soon = (root: HTMLElement) => [...root.querySelectorAll('[data-use-soon]')].map((line) => line.textContent)
const status = (root: HTMLElement) => root.querySelector('[data-search-status]')!.textContent
const everythingMarks = (root: HTMLElement) => [...root.querySelectorAll('[data-recipe-title]')].filter((title) => title.closest('li')!.querySelector('[data-have-everything]')).map((title) => title.textContent)
const readChips = (root: HTMLElement) => [...root.querySelectorAll<HTMLButtonElement>('[data-chip-row] button')].map((chip) => chip.textContent?.trim())
const findChip = (root: HTMLElement, name: string) => [...root.querySelectorAll<HTMLButtonElement>('[data-chip-row] button')].find((chip) => chip.textContent?.trim() === name)!
const findChoice = (name: string) =>
  [...document.body.querySelectorAll<HTMLButtonElement>('[data-order-filter] button')].find((choice) => choice.textContent?.trim() === name)
async function openPanel(root: HTMLElement) {
  root.querySelector<HTMLButtonElement>('[data-filter-open]')!.click()
  await vi.waitFor(() => expect(document.body.querySelector('[data-time-filter]')).not.toBeNull())
}

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  localStorage.clear()
  await clearOffline()
  fits = {
    stocked: true,
    recipes: [
      { recipeId: 'a', missing: ['Leek', 'Rice', 'Kale'], substituted: [], unrecognised: 0, useSoon: [] },
      { recipeId: 'b', missing: ['Leek'], substituted: [], unrecognised: 0, useSoon: [] },
      { recipeId: 'c', missing: [], substituted: [], unrecognised: 0, useSoon: [] },
    ],
  }
})

afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

describe('the pantry on the recipe list on a wide window', () => {
  beforeEach(() => stubViewport(1280))

  it('lists the recipes by fewest things to buy with their words, recipes with no ingredients last, and says how many need nothing', async () => {
    const app = await open('/recipes?sort=pantry')

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Toast', 'Leek rice', 'Stew', 'Water']))
    expect(words(app.root)).toEqual(['Nothing to buy', 'Buy leek', '3 to buy'])
    expect(status(app.root)).toBe('1 recipe needs nothing from the store.')
  })

  it('says You have everything where nothing is missing, with no other words until an order is chosen', async () => {
    const app = await open('/recipes')

    await vi.waitFor(() => expect(everythingMarks(app.root)).toEqual(['Toast']))
    expect(words(app.root)).toEqual([])
    expect(titles(app.root)).toEqual(['Stew', 'Leek rice', 'Toast', 'Water'])
  })

  it('keeps only what can be made now, saying it is checking until the pantry answers', async () => {
    let answer!: (response: Response) => void
    const slow = new Promise<Response>((resolve) => (answer = resolve))
    const app = await mountRoutedApp('/recipes?make=now', { ...buildAnswerRoutes(), [`GET ${base}/pantry/recipes`]: () => slow }, true)

    await vi.waitFor(() => expect(status(app.root)).toBe('Checking the pantry…'))
    expect(titles(app.root)).toEqual([])

    answer(Response.json(fits))

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Toast']))
    expect(words(app.root)).toEqual(['Nothing to buy'])
    expect(everythingMarks(app.root)).toEqual([])
    expect(status(app.root)).toBe('1 of 4 recipes.')
  })

  it('orders only the recipes a filter shows, after the filter sentence', async () => {
    const app = await open('/recipes?sort=pantry&tag=dinner')

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Toast', 'Stew']))
    expect(status(app.root)).toBe('2 of 4 recipes. 1 recipe needs nothing from the store.')
  })

  it('says every recipe needs something when none does not', async () => {
    fits = { stocked: true, recipes: [{ recipeId: 'a', missing: ['Leek'], substituted: [], unrecognised: 0, useSoon: [] }] }
    const app = await open('/recipes?sort=pantry')

    await vi.waitFor(() => expect(status(app.root)).toBe('Every recipe needs something from the store.'))
  })

  it('says the pantry is empty with a link to it, keeps the order, and does not offer Can make now', async () => {
    fits = { stocked: false, recipes: [] }
    const app = await open('/recipes?sort=pantry&make=now')

    await vi.waitFor(() => expect(status(app.root)).toBe('Your pantry is empty.'))
    expect(app.root.querySelector('[data-pantry-link]')!.getAttribute('href')).toBe('/pantry')
    expect(titles(app.root)).toEqual(['Stew', 'Leek rice', 'Toast', 'Water'])
    expect(readChips(app.root)).not.toContain('Can make now')

    await openPanel(app.root)

    expect(document.body.querySelector('[data-pantry-reason]')!.textContent).toContain('Your pantry is empty.')
    expect(document.body.querySelector('[data-pantry-reason] a')!.getAttribute('href')).toBe('/pantry')
    expect(document.body.querySelector('[data-everything-filter] [role="checkbox"]')!.hasAttribute('disabled')).toBe(true)
    expect(document.body.querySelector('[data-order-filter]')).toBeNull()
  })

  it('says it needs a connection when offline and asks nothing', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open('/recipes?sort=pantry')

    await vi.waitFor(() => expect(status(app.root)).toBe('The pantry needs a connection.'))
    expect(titles(app.root)).toEqual(['Stew', 'Leek rice', 'Toast', 'Water'])
    expect(app.requests.some((request) => request.url.includes('/pantry/recipes'))).toBe(false)
  })

  it('reads the fits once more when the connection returns', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open('/recipes?sort=pantry')
    await vi.waitFor(() => expect(status(app.root)).toBe('The pantry needs a connection.'))

    vi.stubGlobal('navigator', { ...navigator, onLine: true })
    window.dispatchEvent(new Event('online'))

    await vi.waitFor(() => expect(titles(app.root)[0]).toBe('Toast'))
  })
})

describe('ordering by food due soon', () => {
  beforeEach(() => {
    stubViewport(1280)
    fits = {
      stocked: true,
      recipes: [
        { recipeId: 'a', missing: ['Leek', 'Rice', 'Kale'], substituted: [], unrecognised: 0, useSoon: [{ name: 'Yogurt', useBy: '2026-12-18' }] },
        { recipeId: 'b', missing: ['Leek'], substituted: [], unrecognised: 0, useSoon: [{ name: 'Milk', useBy: '2026-12-17' }] },
        { recipeId: 'c', missing: [], substituted: [], unrecognised: 0, useSoon: [] },
      ],
    }
  })
  it('asks the date of the device when it reads the fits', async () => {
    const app = await open('/recipes?sort=pantry')

    await vi.waitFor(() => expect(titles(app.root)[0]).toBe('Toast'))
    const read = app.requests.find((request) => request.url.includes('/pantry/recipes'))!
    expect(new URL(read.url, 'http://localhost').searchParams.get('today')).toBe('2026-12-16')
  })

  it('offers the order once the fits are read, with fewest to buy chosen for sort=pantry', async () => {
    const app = await open('/recipes?sort=pantry')
    await vi.waitFor(() => expect(titles(app.root)[0]).toBe('Toast'))

    await openPanel(app.root)

    expect(['By name', 'Fewest to buy', 'Use soon'].map((name) => findChoice(name)!.getAttribute('aria-pressed'))).toEqual(['false', 'true', 'false'])
    expect(soon(app.root)).toEqual(['Use milk by tomorrow', 'Use yogurt by Friday'])
  })

  it('is chosen in the address, orders by the soonest date and says how many recipes use food due, without reading the fits again', async () => {
    const app = await open('/recipes?sort=pantry&tag=dinner')
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Toast', 'Stew']))
    const reads = () => app.requests.filter((request) => request.url.includes('/pantry/recipes')).length
    const before = reads()
    await openPanel(app.root)

    findChoice('Use soon')!.click()

    await vi.waitFor(() => expect(app.where().query.sort).toBe('expiring'))
    expect(app.where().query.tag).toBe('dinner')
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Stew', 'Toast']))
    expect(status(app.root)).toBe('2 of 4 recipes. 1 recipe uses food due in the next 7 days.')
    expect(app.root.querySelector('[data-search-status]')!.getAttribute('role')).toBe('status')
    expect(reads()).toBe(before)
  })

  it('is still the order when the address is followed, and its chip turns it off', async () => {
    const app = await open('/recipes?sort=expiring')

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Leek rice', 'Stew', 'Toast', 'Water']))
    expect(status(app.root)).toBe('2 recipes use food due in the next 7 days.')
    expect(findChip(app.root, 'Use soon').getAttribute('aria-pressed')).toBe('true')
    expect(app.root.querySelector('[data-filter-open]')!.getAttribute('aria-label')).toBe('Filters')

    findChip(app.root, 'Use soon').click()
    await vi.waitFor(() => expect(app.where().query.sort).toBeUndefined())
    expect(titles(app.root)).toEqual(['Stew', 'Leek rice', 'Toast', 'Water'])
  })

  it('is reset by Clear all', async () => {
    const app = await open('/recipes?sort=expiring')
    await openPanel(app.root)

    document.body.querySelector<HTMLButtonElement>('[data-filter-clear]')!.click()

    await vi.waitFor(() => expect(app.where().query.sort).toBeUndefined())
  })
})
