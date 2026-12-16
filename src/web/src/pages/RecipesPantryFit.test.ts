import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeListItem } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const recipe = (id: string, title: string, tags: string[] = []): RecipeListItem => ({ id, title, createdAt: '2026-12-01T00:00:00Z', tags })
const list = [recipe('a', 'Stew', ['dinner']), recipe('b', 'Leek rice'), recipe('c', 'Toast', ['dinner']), recipe('d', 'Water')]
let fits: unknown

const answers = () => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: (request: Request) => Response.json(new URL(request.url).searchParams.has('tag') ? [list[0], list[2]] : list),
  [`GET ${base}/recipes/tags`]: () => Response.json([{ label: 'dinner', count: 2 }]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/pantry/recipes`]: () => Response.json(fits),
})

async function open(path: string) {
  const app = await mountRoutedApp(path, answers(), true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-list]')).not.toBeNull())
  return app
}
const titles = (root: HTMLElement) => [...root.querySelectorAll('[data-recipe-title]')].map((title) => title.textContent)
const words = (root: HTMLElement) => [...root.querySelectorAll('[data-fit-words]')].map((line) => line.textContent)
const status = (root: HTMLElement) => root.querySelector('[data-search-status]')!.textContent

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  fits = {
    stocked: true,
    recipes: [
      { recipeId: 'a', missing: ['Leek', 'Rice', 'Kale'], substituted: [], unrecognised: 0 },
      { recipeId: 'b', missing: ['Leek'], substituted: [], unrecognised: 0 },
      { recipeId: 'c', missing: [], substituted: [], unrecognised: 0 },
    ],
  }
})

afterEach(() => vi.unstubAllGlobals())

describe('What can I make on a wide window', () => {
  beforeEach(() => stubViewport(1280))

  it('lists the recipes by fewest things to buy with their words, recipes with no ingredients last, and says how many need nothing', async () => {
    const app = await open('/recipes?sort=pantry')

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Toast', 'Leek rice', 'Stew', 'Water']))
    expect(words(app.root)).toEqual(['Nothing to buy', 'Buy leek', '3 to buy'])
    expect(status(app.root)).toBe('1 recipe needs nothing from the store.')
  })

  it('is turned on and off in the address, and keeps the list in its order until the answer comes', async () => {
    const app = await open('/recipes')
    expect(titles(app.root)).toEqual(['Stew', 'Leek rice', 'Toast', 'Water'])

    app.root.querySelector<HTMLButtonElement>('[data-pantry-sort]')!.click()
    await vi.waitFor(() => expect(app.where().query.sort).toBe('pantry'))
    await vi.waitFor(() => expect(titles(app.root)[0]).toBe('Toast'))

    app.root.querySelector<HTMLButtonElement>('[data-clear-filters]')!.click()
    await vi.waitFor(() => expect(app.where().query.sort).toBeUndefined())
    expect(titles(app.root)).toEqual(['Stew', 'Leek rice', 'Toast', 'Water'])
    expect(words(app.root)).toEqual([])
  })

  it('orders only the recipes a filter shows, after the filter sentence', async () => {
    const app = await open('/recipes?sort=pantry&tag=dinner')

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Toast', 'Stew']))
    expect(status(app.root)).toBe('2 recipes tagged dinner. 1 recipe needs nothing from the store.')
  })

  it('says every recipe needs something when none does not', async () => {
    fits = { stocked: true, recipes: [{ recipeId: 'a', missing: ['Leek'], substituted: [], unrecognised: 0 }] }
    const app = await open('/recipes?sort=pantry')

    await vi.waitFor(() => expect(status(app.root)).toBe('Every recipe needs something from the store.'))
  })

  it('says the pantry is empty with a link to it, and keeps the order', async () => {
    fits = { stocked: false, recipes: [] }
    const app = await open('/recipes?sort=pantry')

    await vi.waitFor(() => expect(status(app.root)).toBe('Your pantry is empty.'))
    expect(app.root.querySelector('[data-pantry-link]')!.getAttribute('href')).toBe('/pantry')
    expect(titles(app.root)).toEqual(['Stew', 'Leek rice', 'Toast', 'Water'])
  })

  it('says it needs a connection when offline and asks nothing', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open('/recipes?sort=pantry')

    await vi.waitFor(() => expect(status(app.root)).toBe('What can I make needs a connection.'))
    expect(titles(app.root)).toEqual(['Stew', 'Leek rice', 'Toast', 'Water'])
    expect(app.requests.some((request) => request.url.includes('/pantry/recipes'))).toBe(false)
  })

  it('reads the fits once more when the connection returns', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open('/recipes?sort=pantry')
    await vi.waitFor(() => expect(status(app.root)).toBe('What can I make needs a connection.'))

    vi.stubGlobal('navigator', { ...navigator, onLine: true })
    window.dispatchEvent(new Event('online'))

    await vi.waitFor(() => expect(titles(app.root)[0]).toBe('Toast'))
  })
})

describe('What can I make on a phone', () => {
  beforeEach(() => stubViewport(390))

  it('is the first chip of the row, even with no cookbooks or tags', async () => {
    const app = await open('/recipes')

    const chips = [...app.root.querySelectorAll<HTMLButtonElement>('[data-chip-row] button')]
    expect(chips[0]!.textContent?.trim()).toBe('What can I make')
    expect(chips[0]!.getAttribute('aria-pressed')).toBe('false')
  })
})
