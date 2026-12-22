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
const list: RecipeListItem[] = [{ id: 'a', title: 'Soup', createdAt: '2026-12-01T00:00:00Z', tags: ['dinner'], totalMinutes: 40 }]
const answers = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: () => Response.json(list),
  [`GET ${base}/recipes/tags`]: () => Response.json(tags),
  [`GET ${base}/cookbooks`]: () => Response.json(books),
}

async function open(path = '/recipes') {
  const app = await mountRoutedApp(path, answers, true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-list]')).not.toBeNull())
  return app
}
const findAllChips = (root: HTMLElement) => [...root.querySelectorAll<HTMLButtonElement>('[data-chip-row] button')]
const filterButton = (root: HTMLElement) => root.querySelector<HTMLElement>('[data-filter-open]')!

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
})

afterEach(() => vi.unstubAllGlobals())

describe('the controls above the recipes on a wide window', () => {
  beforeEach(() => stubViewport(1280))

  it('are the title with the number of recipes, search, Filter and Add, with no chip row', async () => {
    const app = await open()

    expect(app.root.querySelector('h1')!.textContent).toBe('Recipes')
    expect(app.root.querySelector('[data-recipe-count]')!.textContent).toBe('1')
    expect(app.root.querySelector('input[type="search"]')!.getAttribute('placeholder')).toBe('Search recipes')
    expect(filterButton(app.root).getAttribute('aria-label')).toBe('Filter')
    expect(app.root.querySelector('button[aria-label="Add a recipe"]')).not.toBeNull()
    expect(app.root.querySelector('[data-chip-row]')).toBeNull()
  })

  it('say in the Filter button how many filters are on, in its name and on screen', async () => {
    const app = await open(`/recipes?cookbook=${id(1)}&tag=dinner&tag=quick`)

    await vi.waitFor(() => expect(filterButton(app.root).getAttribute('aria-label')).toBe('Filter, 3 on'))
    expect(filterButton(app.root).textContent).toContain('3')
  })

  it('say what is shown while a filter is on, with a Clear button that takes the filter off', async () => {
    const app = await open('/recipes?tag=dinner')

    await vi.waitFor(() => expect(app.root.querySelector('[data-search-status]')!.textContent).toContain('tagged dinner'))
    app.root.querySelector<HTMLButtonElement>('[data-clear-filters]')!.click()

    await vi.waitFor(() => expect(app.where().query.tag).toBeUndefined())
    expect(app.root.querySelector('[data-clear-filters]')).toBeNull()
  })

  it('give each recipe a line of its time, with no tags', async () => {
    const app = await open()

    expect(app.root.querySelector('[data-recipe-line]')!.textContent).toBe('40 min')
  })
})

describe('the controls above the recipes on a phone', () => {
  beforeEach(() => stubViewport(390))

  it('are the title and a full-height Add, then search and a Filter icon with a name', async () => {
    const app = await open()

    expect(app.root.querySelector('[data-recipe-count]')).toBeNull()
    const add = app.root.querySelector<HTMLElement>('button[aria-label="Add a recipe"]')!
    expect(add.className).toContain('min-h-(--kf-control)')
    expect(filterButton(app.root).textContent?.trim()).toBe('')
    expect(filterButton(app.root).getAttribute('aria-label')).toBe('Filter')
  })

  it('show one row of the first five cookbooks and then the first five tags, as toggles without counts', async () => {
    const app = await open()

    expect(findAllChips(app.root).map((c) => c.textContent?.trim())).toEqual([
      'What can I make', 'Weeknights', 'Sundays', 'Baking', 'Grilling', 'Soups', 'dinner', 'quick', 'vegetarian', 'batch', 'breakfast',
    ])
    expect(findAllChips(app.root).every((c) => !c.hasAttribute('aria-label'))).toBe(true)
  })

  it('add tags up but choose one cookbook at a time', async () => {
    const app = await open()
    const chip = (name: string) => findAllChips(app.root).find((c) => c.textContent?.trim() === name)!

    chip('dinner').click()
    await vi.waitFor(() => expect([app.where().query.tag].flat()).toEqual(['dinner']))
    chip('quick').click()
    await vi.waitFor(() => expect([app.where().query.tag].flat()).toEqual(['dinner', 'quick']))
    chip('Sundays').click()
    await vi.waitFor(() => expect(app.where().query.cookbook).toBe(id(2)))
    chip('Baking').click()
    await vi.waitFor(() => expect(app.where().query.cookbook).toBe(id(3)))
    expect(chip('Sundays').getAttribute('aria-pressed')).toBe('false')
    expect(chip('Baking').getAttribute('aria-pressed')).toBe('true')
    chip('Baking').click()
    await vi.waitFor(() => expect(app.where().query.cookbook).toBeUndefined())
  })

  it('also show a chosen cookbook or tag that falls beyond the first five', async () => {
    const app = await open(`/recipes?cookbook=${id(7)}&tag=party`)

    await vi.waitFor(() => expect(findAllChips(app.root).map((c) => c.textContent?.trim())).toContain('Archive'))
    expect(findAllChips(app.root).map((c) => c.textContent?.trim())).toContain('party')
    expect(findAllChips(app.root)).toHaveLength(13)
  })

  it('count the filters on in the Filter button name', async () => {
    const app = await open('/recipes?tag=dinner')

    await vi.waitFor(() => expect(filterButton(app.root).getAttribute('aria-label')).toBe('Filter, 1 on'))
  })
})
