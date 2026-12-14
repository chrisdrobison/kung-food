import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeListItem } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { problem, cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const sundays = '33333333-0000-4000-8000-000000000001'
const quick = '33333333-0000-4000-8000-000000000002'
const item = (id: string, title: string): RecipeListItem => ({ id, title, createdAt: '2026-12-01T00:00:00Z', tags: [] })
const everything = [item('a', 'Lentil soup'), item('b', 'Barley stew'), item('c', 'Pancakes')]
const inSundays = [item('b', 'Barley stew')]
const cookbooks = [
  { id: sundays, name: 'Sundays', recipeCount: 1 },
  { id: quick, name: 'Quick', recipeCount: 0 },
]
const online = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json(cookbooks),
}
const titles = (root: HTMLElement) => [...root.querySelectorAll('main ul[data-recipe-list] a')].map((a) => a.querySelector('span span')?.textContent?.trim())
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
const chooser = (root: HTMLElement) => root.querySelector<HTMLSelectElement>('[data-cookbook-filter] select')
const choose = (select: HTMLSelectElement, value: string) => {
  select.value = value
  select.dispatchEvent(new Event('change', { bubbles: true }))
}

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stubViewport(1360)
})

afterEach(() => vi.unstubAllGlobals())

describe('filtering the recipes list by cookbook', () => {
  it('offers the cookbooks by name and puts the chosen one in the address', async () => {
    const app = await open('/recipes')
    await vi.waitFor(() => expect(chooser(app.root)).not.toBeNull())
    const select = chooser(app.root)!
    expect([...select.options].map((o) => o.textContent)).toEqual(['Any cookbook', 'Sundays', 'Quick'])

    choose(select, sundays)

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Barley stew']))
    expect(app.where().query.cookbook).toBe(sundays)
    expect(status(app.root)).toBe('1 recipe in the cookbook Sundays.')
    expect(listed(app.requests).at(-1)!.get('cookbook')).toBe(sundays)

    choose(select, '')

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Lentil soup', 'Barley stew', 'Pancakes']))
    expect(app.where().query.cookbook).toBeUndefined()
  })

  it('reads the cookbook from the address and asks with the search and the tags as well', async () => {
    const app = await open(`/recipes?cookbook=${sundays}&q=barley&tag=soup`)

    await vi.waitFor(() => expect(chooser(app.root)!.value).toBe(sundays))
    await vi.waitFor(() => {
      const asked = listed(app.requests).at(-1)!
      expect([asked.get('q'), asked.getAll('tag'), asked.get('cookbook')]).toEqual(['barley', ['soup'], sundays])
    })
  })

  it('has no chooser when the household has no cookbooks', async () => {
    const app = await open('/recipes', { [`GET ${base}/cookbooks`]: () => Response.json([]) })
    await app.settle()

    expect(app.root.querySelector('[data-cookbook-filter]')).toBeNull()
  })

  it('says a cookbook that is not in the household is not, and offers to clear it', async () => {
    const app = await open(`/recipes?cookbook=${quick}`, {
      [`GET ${base}/recipes`]: (request) =>
        new URL(request.url).searchParams.has('cookbook')
          ? problem(404, 'no-such-cookbook', 'There is no cookbook with that id in this household.')
          : Response.json(everything),
    })

    await vi.waitFor(() => expect(app.root.textContent).toContain('That cookbook is not in this household.'))
    expect(titles(app.root)).toEqual([])

    app.button('Clear search and filters').click()

    await vi.waitFor(() => expect(app.where().query.cookbook).toBeUndefined())
  })

  it('ignores a cookbook in the address that is not an id', async () => {
    const app = await open('/recipes?cookbook=nope')

    expect(titles(app.root)).toEqual(['Lentil soup', 'Barley stew', 'Pancakes'])
    expect(listed(app.requests).every((q) => !q.has('cookbook'))).toBe(true)
  })

  it('disables the chooser offline and says so instead of showing a wrong list', async () => {
    const offline = () => Promise.reject(new TypeError('Failed to fetch')) as never
    const app = await open(`/recipes?cookbook=${sundays}`, {
      [`GET ${base}/cookbooks`]: offline,
      [`GET ${base}/recipes`]: (request) => (new URL(request.url).searchParams.has('cookbook') ? offline() : Response.json(everything)),
    })

    await vi.waitFor(() => expect(chooser(app.root)!.disabled).toBe(true))
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-offline]')!.textContent).toBe('Cookbooks need a connection.'))
    expect(app.root.textContent!.match(/need a connection/g)).toHaveLength(1)
    expect(titles(app.root)).toEqual([])
    expect(app.root.querySelector('[data-search-on-device]')).toBeNull()
  })
})
