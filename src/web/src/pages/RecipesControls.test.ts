import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeListItem } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const id = (n: number) => `33333333-0000-4000-8000-00000000000${n}`
const books = ['Weeknights', 'Sundays', 'Baking', 'Grilling', 'Soups', 'Holidays', 'Archive'].map((name, at) => ({
  id: id(at + 1),
  name,
  description: null,
  recipeCount: 9 - at,
}))
const tags = ['dinner', 'quick', 'vegetarian', 'batch', 'breakfast', 'freezer', 'party'].map((label, at) => ({ label, count: 9 - at }))
const list: RecipeListItem[] = [
  { id: 'a', title: 'Soup', createdAt: '2026-12-01T00:00:00Z', tags: ['dinner', 'quick', 'party'], totalMinutes: 40, cookbookIds: ['33333333-0000-4000-8000-000000000001', '33333333-0000-4000-8000-000000000007'] },
]
const stocked = { stocked: true, recipes: [] }
const answers = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: () => Response.json(list),
  [`GET ${base}/recipes/tags`]: () => Response.json(tags),
  [`GET ${base}/cookbooks`]: () => Response.json(books),
  [`GET ${base}/pantry/recipes`]: () => Response.json(stocked),
}

async function open(path = '/recipes') {
  const app = await mountRoutedApp(path, answers, true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-list]')).not.toBeNull())
  return app
}
const findAllChips = (root: HTMLElement) => [...root.querySelectorAll<HTMLButtonElement>('[data-chip-row] button')]
const readChips = (root: HTMLElement) => findAllChips(root).map((chip) => chip.textContent?.trim())
const findChip = (root: HTMLElement, name: string) => findAllChips(root).find((chip) => chip.textContent?.trim() === name)!
const filterButton = (root: HTMLElement) => root.querySelector<HTMLElement>('[data-filter-open]')!

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
})

afterEach(() => vi.unstubAllGlobals())

describe('the controls above the recipes on a wide window', () => {
  beforeEach(() => stubViewport(1280))

  it('are the title, search, Add a recipe, the quick filters and Filters', async () => {
    const app = await open()

    expect(app.root.querySelector('h1')!.textContent).toBe('Recipes')
    expect(app.root.querySelector('input[type="search"]')!.getAttribute('placeholder')).toBe('Search a name or an ingredient')
    expect(filterButton(app.root).getAttribute('aria-label')).toBe('Filters')
    expect(app.root.querySelector('[data-add-recipe]')!.textContent?.trim()).toBe('Add a recipe')
    await vi.waitFor(() => expect(readChips(app.root)).toEqual(['All 1', 'Can make now', '30 min or less', 'dinner', 'Never cooked']))
    expect(app.root.querySelector('[data-cookbooks-link]')).toBeNull()
  })

  it('say in the Filters button how many filters are on, in its name and on screen', async () => {
    const app = await open(`/recipes?cookbook=${id(1)}&tag=dinner&tag=quick`)

    await vi.waitFor(() => expect(filterButton(app.root).getAttribute('aria-label')).toBe('Filters, 3 on'))
    expect(app.root.querySelector('[data-filter-badge]')!.textContent).toBe('3')
  })

  it('press a quick filter on and keep it in place, and All takes everything off', async () => {
    const app = await open()
    await vi.waitFor(() => expect(findChip(app.root, 'dinner')).toBeDefined())
    const dinner = findChip(app.root, 'dinner')

    dinner.click()

    await vi.waitFor(() => expect(dinner.getAttribute('aria-pressed')).toBe('true'))
    expect(findChip(app.root, 'dinner')).toBe(dinner)
    expect(findChip(app.root, 'All 1').getAttribute('aria-pressed')).toBe('false')
    expect(app.root.querySelector('[data-search-status]')!.textContent).toBe('1 of 1 recipe.')

    findChip(app.root, 'All 1').click()

    await vi.waitFor(() => expect(app.where().query.tag).toBeUndefined())
    expect(findChip(app.root, 'All 1').getAttribute('aria-pressed')).toBe('true')
  })

  it('give each recipe a line of its time and when it was cooked, with no tags', async () => {
    const app = await open()

    expect(app.root.querySelector('[data-recipe-line]')!.textContent).toBe('40 min · never cooked')
  })
})

describe('the controls above the recipes on a phone', () => {
  beforeEach(() => stubViewport(390))

  it('are the title, a Cookbooks link and a full-height Add, then search and Filters', async () => {
    const app = await open()

    expect(app.root.querySelector('[data-cookbooks-link]')!.getAttribute('href')).toBe('/cookbooks')
    const add = app.root.querySelector<HTMLElement>('button[aria-label="Add a recipe"]')!
    expect(add.className).toContain('min-h-(--kf-control)')
    expect(app.root.querySelector('input[type="search"]')!.getAttribute('placeholder')).toBe('Search a name')
    expect(filterButton(app.root).textContent?.trim()).toBe('Filters')
    expect(app.root.querySelector('[data-chip-row]')).toBeNull()
  })

  it('show only what is chosen, each with a name, and a press takes it off', async () => {
    const app = await open(`/recipes?cookbook=${id(7)}&tag=party&time=60`)

    await vi.waitFor(() => expect(readChips(app.root)).toEqual(['1 hr or less', 'Archive', 'party']))
    expect(findAllChips(app.root).every((chip) => chip.getAttribute('aria-pressed') === 'true')).toBe(true)

    findChip(app.root, 'Archive').click()

    await vi.waitFor(() => expect(app.where().query.cookbook).toBeUndefined())
    expect(readChips(app.root)).toEqual(['1 hr or less', 'party'])
  })
})
