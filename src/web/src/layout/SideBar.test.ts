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
const books = [
  ['Weeknights', 9],
  ['Sundays', 7],
  ['Baking', 7],
  ['Grilling', 5],
  ['Soups', 4],
  ['Holidays', 2],
  ['Archive', 1],
].map(([name, recipeCount], at) => ({ id: id(at + 1), name, description: null, recipeCount }))
const tags = [
  { label: 'dinner', count: 8 },
  { label: 'quick', count: 5 },
  { label: 'vegetarian', count: 4 },
]
const makeItem = (title: string): RecipeListItem => ({ id: `r-${title}`, title, createdAt: '2026-12-01T00:00:00Z', tags: [] })

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: () => Response.json([makeItem('Soup')]),
  [`GET ${base}/recipes/tags`]: () => Response.json(tags),
  [`GET ${base}/cookbooks`]: () => Response.json(books),
  ...extra,
})

async function open(path = '/recipes', extra: Answers = {}) {
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra), true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-side-group]')).not.toBeNull())
  return app
}
const group = (root: HTMLElement, name: string) => root.querySelector<HTMLElement>(`[data-side-group="${name}"]`)
const findAllEntries = (root: HTMLElement, name: string) => [...(group(root, name)?.querySelectorAll<HTMLAnchorElement>('[data-side-entry]') ?? [])]
const names = (root: HTMLElement, name: string) => findAllEntries(root, name).map((a) => a.getAttribute('aria-label'))

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stubViewport(1280)
})

afterEach(() => vi.unstubAllGlobals())

describe('the side bar cookbooks', () => {
  it('lists the five cookbooks with the most recipes, ties by name, each named with its count and showing it', async () => {
    const app = await open()

    expect(names(app.root, 'cookbooks')).toEqual([
      'Weeknights, 9 recipes',
      'Baking, 7 recipes',
      'Sundays, 7 recipes',
      'Grilling, 5 recipes',
      'Soups, 4 recipes',
    ])
    expect(findAllEntries(app.root, 'cookbooks')[0]!.textContent).toContain('9')
  })

  it('lives in the one main navigation, as a list named by its heading', async () => {
    const app = await open()

    const navs = app.root.querySelectorAll('nav')
    expect(navs).toHaveLength(1)
    expect(navs[0]!.getAttribute('aria-label')).toBe('Main')
    const list = group(app.root, 'cookbooks')!.querySelector('ul')!
    expect(navs[0]!.contains(list)).toBe(true)
    expect(document.getElementById(list.getAttribute('aria-labelledby')!)!.textContent).toBe('Cookbooks')
  })

  it('opens the rest in place with Show all and closes them again with Show fewer', async () => {
    const app = await open()
    const more = group(app.root, 'cookbooks')!.querySelector<HTMLButtonElement>('[data-side-more]')!
    expect(more.textContent?.trim()).toBe('Show all 7')
    expect(more.getAttribute('aria-expanded')).toBe('false')

    more.click()
    await vi.waitFor(() => expect(findAllEntries(app.root, 'cookbooks')).toHaveLength(7))
    expect(more.textContent?.trim()).toBe('Show fewer')
    expect(more.getAttribute('aria-expanded')).toBe('true')

    more.click()
    await vi.waitFor(() => expect(findAllEntries(app.root, 'cookbooks')).toHaveLength(5))
  })

  it('leads to the list filtered by that cookbook alone, and marks the chosen entry', async () => {
    const app = await open('/plan')

    findAllEntries(app.root, 'cookbooks')[0]!.click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes?cookbook=${id(1)}`))
    await vi.waitFor(() => expect(findAllEntries(app.root, 'cookbooks')[0]!.getAttribute('aria-current')).toBe('true'))
    expect(findAllEntries(app.root, 'cookbooks')[1]!.hasAttribute('aria-current')).toBe(false)
  })

  it('shows a chosen cookbook that is beyond the first five', async () => {
    const app = await open(`/recipes?cookbook=${id(7)}`)

    expect(names(app.root, 'cookbooks').slice(-1)).toEqual(['Archive, 1 recipe'])
    expect(findAllEntries(app.root, 'cookbooks')).toHaveLength(6)
    expect(findAllEntries(app.root, 'cookbooks')[5]!.getAttribute('aria-current')).toBe('true')
  })

  it('makes Recipes show everything again, with the search box and the filters cleared', async () => {
    const app = await open(`/recipes?q=soup&tag=quick&cookbook=${id(1)}`)
    await vi.waitFor(() => expect(app.input('Search recipes').value).toBe('soup'))

    const recipes = [...app.root.querySelectorAll<HTMLAnchorElement>('nav a')].find((a) => a.textContent?.trim() === 'Recipes')!
    recipes.click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
    await vi.waitFor(() => expect(app.input('Search recipes').value).toBe(''))
    expect(findAllEntries(app.root, 'cookbooks').some((a) => a.hasAttribute('aria-current'))).toBe(false)
  })

  it('has no Tags group, whatever tags the household has', async () => {
    const app = await open()

    expect(group(app.root, 'tags')).toBeNull()
    expect(app.root.querySelector('nav')!.textContent).not.toContain('Tags')
  })

  it('draws no cookbooks heading without cookbooks', async () => {
    const app = await mountRoutedApp('/recipes', buildAnswerRoutes({ [`GET ${base}/cookbooks`]: () => Response.json([]) }), true)
    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-list]')).not.toBeNull())

    expect(group(app.root, 'cookbooks')).toBeNull()
    expect(app.root.querySelector('nav [id="side-cookbooks"]')).toBeNull()
  })

  it('says without a connection that cookbooks need one', async () => {
    const offline = () => Promise.reject(new TypeError('Failed to fetch')) as never
    const app = await open('/recipes', {
      [`GET ${base}/cookbooks`]: offline,
      [`GET ${base}/recipes/tags`]: offline,
      [`GET ${base}/recipes`]: offline,
    })

    expect(group(app.root, 'cookbooks')!.textContent).toContain('Cookbooks need a connection.')
    expect(findAllEntries(app.root, 'cookbooks')).toEqual([])
  })

  it('is not on a phone, where the chip row takes its place', async () => {
    stubViewport(390)
    const app = await mountRoutedApp('/recipes', buildAnswerRoutes(), true)
    await vi.waitFor(() => expect(app.root.querySelector('[data-chip-row]')).not.toBeNull())

    expect(app.root.querySelector('[data-side-group]')).toBeNull()
  })
})
