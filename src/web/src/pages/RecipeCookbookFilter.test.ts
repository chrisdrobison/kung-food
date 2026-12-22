import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeListItem } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { makeProblemResponse, cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const sundays = '33333333-0000-4000-8000-000000000001'
const quick = '33333333-0000-4000-8000-000000000002'
const makeItem = (id: string, title: string): RecipeListItem => ({ id, title, createdAt: '2026-12-01T00:00:00Z', tags: [] })
const everything = [makeItem('a', 'Lentil soup'), makeItem('b', 'Barley stew'), makeItem('c', 'Pancakes')]
const inSundays = [makeItem('b', 'Barley stew')]
const cookbooks = [
  { id: sundays, name: 'Sundays', recipeCount: 1 },
  { id: quick, name: 'Quick', recipeCount: 0 },
]
const online = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json(cookbooks),
}
const titles = (root: HTMLElement) => [...root.querySelectorAll('main ul[data-recipe-list] [data-recipe-title]')].map((e) => e.textContent?.trim())
const status = (root: HTMLElement) => root.querySelector('[data-search-status]')!.textContent!.trim()
const listed = (requests: Request[]) => requests.filter((r) => new URL(r.url).pathname === `${base}/recipes`).map((r) => new URL(r.url).searchParams)
const answerList = (request: Request) =>
  Response.json(new URL(request.url).searchParams.get('cookbook') === sundays ? inSundays : everything)

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
async function open(path: string, answers: Answers = {}) {
  const app = await mountRoutedApp(path, { ...online, [`GET ${base}/recipes`]: answerList, ...answers }, true)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipes'))
  return app
}
type App = Awaited<ReturnType<typeof mountRoutedApp>>
const sheet = () => document.body.querySelector<HTMLElement>('[data-filter-sheet], [role="dialog"]')
const findAllToggles = () => [...document.body.querySelectorAll<HTMLButtonElement>('[data-cookbook-toggle]')]
async function openSheet(app: App) {
  app.root.querySelector<HTMLButtonElement>('[data-filter-open]')!.click()
  await vi.waitFor(() => expect(sheet()).not.toBeNull())
}
const findAllSideEntries = (root: HTMLElement) => [...root.querySelectorAll<HTMLAnchorElement>('[data-side-group="cookbooks"] [data-side-entry]')]

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stubViewport(1360)
})

afterEach(() => vi.unstubAllGlobals())

describe('filtering the recipes list by cookbook', () => {
  it('offers every cookbook by name in the Filter sheet and puts the chosen one in the address', async () => {
    const app = await open('/recipes')
    await vi.waitFor(() => expect(app.root.querySelector('[data-filter-open]')).not.toBeNull())
    await openSheet(app)
    expect(findAllToggles().map((t) => t.textContent?.trim())).toEqual(['Sundays', 'Quick'])

    findAllToggles()[0]!.click()

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Barley stew']))
    expect(app.where().query.cookbook).toBe(sundays)
    expect(status(app.root)).toBe('1 recipe in the cookbook Sundays.')
    expect(listed(app.requests).at(-1)!.get('cookbook')).toBe(sundays)
    expect(findAllToggles()[0]!.getAttribute('aria-pressed')).toBe('true')
    expect(app.root.querySelector('[data-filter-open]')!.getAttribute('aria-label')).toBe('Filter, 1 on')

    findAllToggles()[0]!.click()

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Lentil soup', 'Barley stew', 'Pancakes']))
    expect(app.where().query.cookbook).toBeUndefined()
  })

  it('leads from a cookbook in the side bar to the list filtered by it alone, marking it', async () => {
    const app = await open('/recipes?q=soup&tag=dinner')
    await vi.waitFor(() => expect(findAllSideEntries(app.root)).toHaveLength(2))
    expect(findAllSideEntries(app.root).map((a) => a.getAttribute('aria-label'))).toEqual(['Sundays, 1 recipe', 'Quick, 0 recipes'])

    findAllSideEntries(app.root)[0]!.click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes?cookbook=${sundays}`))
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Barley stew']))
    expect(findAllSideEntries(app.root)[0]!.getAttribute('aria-current')).toBe('true')
    expect(findAllSideEntries(app.root)[1]!.hasAttribute('aria-current')).toBe(false)
    expect(app.input('Search recipes').value).toBe('')
  })

  it('reads the cookbook from the address and asks with the search and the tags as well', async () => {
    const app = await open(`/recipes?cookbook=${sundays}&q=barley&tag=soup`)

    await vi.waitFor(() => expect(findAllSideEntries(app.root)[0]?.getAttribute('aria-current')).toBe('true'))
    await vi.waitFor(() => {
      const asked = listed(app.requests).at(-1)!
      expect([asked.get('q'), asked.getAll('tag'), asked.get('cookbook')]).toEqual(['barley', ['soup'], sundays])
    })
  })

  it('draws no cookbook group when the household has none, and the sheet still leads to the cookbooks page', async () => {
    const app = await open('/recipes', { [`GET ${base}/cookbooks`]: () => Response.json([]) })
    await app.settle()
    await openSheet(app)

    expect(app.root.querySelector('[data-side-group="cookbooks"]')).toBeNull()
    expect(app.root.textContent).not.toContain('Cookbooks need a connection')
    expect(document.body.querySelector('[data-cookbook-toggle]')).toBeNull()
    expect(document.body.querySelector('[data-cookbook-filter] a[href="/cookbooks"]')?.textContent).toContain('Edit cookbooks')
  })

  it('says a cookbook that is not in the household is not, and offers to clear it', async () => {
    const app = await open(`/recipes?cookbook=${quick}`, {
      [`GET ${base}/recipes`]: (request) =>
        new URL(request.url).searchParams.has('cookbook')
          ? makeProblemResponse(404, 'no-such-cookbook', 'There is no cookbook with that id in this household.')
          : Response.json(everything),
    })

    await vi.waitFor(() => expect(app.root.textContent).toContain('That cookbook is not in this household.'))
    expect(titles(app.root)).toEqual([])

    app.root.querySelector<HTMLButtonElement>('[data-clear-filters]')!.click()

    await vi.waitFor(() => expect(app.where().query.cookbook).toBeUndefined())
  })

  it('ignores a cookbook in the address that is not an id', async () => {
    const app = await open('/recipes?cookbook=nope')

    expect(titles(app.root)).toEqual(['Lentil soup', 'Barley stew', 'Pancakes'])
    expect(listed(app.requests).every((q) => !q.has('cookbook'))).toBe(true)
  })

  it('says offline that cookbooks need a connection, in the side bar and the sheet, instead of showing a wrong list', async () => {
    const offline = () => Promise.reject(new TypeError('Failed to fetch')) as never
    const app = await open(`/recipes?cookbook=${sundays}`, {
      [`GET ${base}/cookbooks`]: offline,
      [`GET ${base}/recipes`]: (request) => (new URL(request.url).searchParams.has('cookbook') ? offline() : Response.json(everything)),
    })

    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbooks-offline]')!.textContent).toBe('Cookbooks need a connection.'))
    await openSheet(app)
    expect(document.body.querySelector('[data-cookbook-offline]')!.textContent).toBe('Cookbooks need a connection.')
    expect(findAllToggles()).toEqual([])
    expect(titles(app.root)).toEqual([])
    expect(app.root.querySelector('[data-search-on-device]')).toBeNull()
  })
})
