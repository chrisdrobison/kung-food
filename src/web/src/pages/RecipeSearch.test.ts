import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeListItem } from '@/api'
import { clearOffline, writeOffline } from '@/features/offline/offlineStore'
import { makeProblemResponse, cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const listPath = `GET /api/households/${householdId}/recipes`
const online = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
}
const makeItem = (id: string, title: string, over: Partial<RecipeListItem> = {}): RecipeListItem => ({
  id,
  title,
  createdAt: '2026-12-01T00:00:00Z',
  tags: [],
  ...over,
})
const everything = [makeItem(soupId, 'Lentil soup'), makeItem('b', 'Barley stew'), makeItem('c', 'Pancakes')]
const findAskedRequests = (requests: Request[]) =>
  requests.map((r) => new URL(r.url)).filter((u) => u.pathname.endsWith('/recipes') && u.searchParams.has('q')).map((u) => u.searchParams.get('q'))
const text = (root: HTMLElement) => root.querySelector('main')!.textContent!
const status = (root: HTMLElement) => root.querySelector('[role="status"][data-search-status]')!.textContent!.trim()
const titles = (root: HTMLElement) => [...root.querySelectorAll('main ul[data-recipe-list] [data-recipe-title]')].map((e) => e.textContent?.trim())
const matchLines = (root: HTMLElement) => [...root.querySelectorAll('[data-match-line]')].map((e) => e.textContent?.trim())
const wait = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms))

type App = Awaited<ReturnType<typeof mountRoutedApp>>
async function open(path: string, answers: Record<string, (request: Request) => Response | Promise<Response>>) {
  const app = await mountRoutedApp(path, { ...online, ...answers }, true)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipes'))
  return app
}
const search = (app: App, value: string) => app.type(app.input('Search recipes'), value)
const answerSearch = (answers: Record<string, Response>) => (request: Request) => {
  const q = new URL(request.url).searchParams.get('q')
  return q === null ? Response.json(everything) : (answers[q] ?? Response.json([])).clone()
}

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stubViewport(1360)
})

afterEach(() => vi.unstubAllGlobals())

describe('searching the recipes list', () => {
  it('has a labelled search field above the list', async () => {
    const app = await open('/recipes', { [listPath]: answerSearch({}) })
    const input = app.input('Search recipes')
    expect(input.type).toBe('search')
    const list = app.root.querySelector('main ul[data-recipe-list]')!
    expect(input.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(titles(app.root)).toEqual(['Lentil soup', 'Barley stew', 'Pancakes'])
    expect(findAskedRequests(app.requests)).toEqual([])
  })

  it('waits 250 ms after the last key before asking, and asks once with the last words', async () => {
    const app = await open('/recipes', { [listPath]: answerSearch({}) })
    search(app, 'le')
    await wait(120)
    search(app, 'lentl')
    await wait(150)
    expect(findAskedRequests(app.requests)).toEqual([])
    await vi.waitFor(() => expect(findAskedRequests(app.requests)).toEqual(['lentl']))
  })

  it('shows the matches with the part that matched, and announces the count', async () => {
    const answers = {
      lentl: Response.json([
        makeItem('b', 'Barley stew', { match: { kind: 'Ingredient', text: '2 cups red lentils' } }),
        makeItem('d', 'Dal', { match: { kind: 'Note', text: 'Lentils keep.' } }),
        makeItem('e', 'Chili', { match: { kind: 'Step', text: 'Add the lentils.' } }),
      ]),
    }
    const app = await open('/recipes', { [listPath]: answerSearch(answers) })

    search(app, 'lentl')

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Barley stew', 'Dal', 'Chili']))
    expect(matchLines(app.root)).toEqual(['Ingredient: 2 cups red lentils', 'Note: Lentils keep.', 'Step: Add the lentils.'])
    expect(status(app.root)).toBe('3 recipes match "lentl".')
  })

  it('says a single match in the singular', async () => {
    const app = await open('/recipes', { [listPath]: answerSearch({ pie: Response.json([makeItem('p', 'Pie')]) }) })
    search(app, 'pie')
    await vi.waitFor(() => expect(status(app.root)).toBe('1 recipe matches "pie".'))
    expect(matchLines(app.root)).toEqual([])
  })

  it('keeps the previous results with a quiet Searching status until the new answer comes', async () => {
    let release!: (response: Response) => void
    const slow = new Promise<Response>((resolve) => (release = resolve))
    const app = await open('/recipes', {
      [listPath]: (request) => {
        const q = new URL(request.url).searchParams.get('q')
        if (q === null) return Response.json(everything)
        return q === 'one' ? Response.json([makeItem('b', 'Barley stew')]) : slow
      },
    })
    search(app, 'one')
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Barley stew']))

    search(app, 'two')
    await vi.waitFor(() => expect(status(app.root)).toBe('Searching…'))
    expect(titles(app.root)).toEqual(['Barley stew'])

    release(Response.json([makeItem('c', 'Pancakes')]))
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Pancakes']))
    expect(status(app.root)).toBe('1 recipe matches "two".')
  })

  it('ignores an older answer that arrives after a newer one', async () => {
    let release!: (response: Response) => void
    const slow = new Promise<Response>((resolve) => (release = resolve))
    const app = await open('/recipes', {
      [listPath]: (request) => {
        const q = new URL(request.url).searchParams.get('q')
        if (q === null) return Response.json(everything)
        return q === 'old' ? slow : Response.json([makeItem('c', 'Pancakes')])
      },
    })
    search(app, 'old')
    await vi.waitFor(() => expect(findAskedRequests(app.requests)).toEqual(['old']))
    search(app, 'new')
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Pancakes']))

    release(Response.json([makeItem('b', 'Barley stew')]))
    await app.settle()

    expect(titles(app.root)).toEqual(['Pancakes'])
    expect(status(app.root)).toBe('1 recipe matches "new".')
  })

  it('fills the field from ?q= and searches for it', async () => {
    const app = await open('/recipes?q=lentl', {
      [listPath]: answerSearch({ lentl: Response.json([makeItem('b', 'Barley stew')]) }),
    })
    expect(app.input('Search recipes').value).toBe('lentl')
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Barley stew']))
    expect(findAskedRequests(app.requests)).toEqual(['lentl'])
  })

  it('writes the search into the address and takes it out when cleared', async () => {
    const app = await open('/recipes', { [listPath]: answerSearch({ pie: Response.json([makeItem('p', 'Pie')]) }) })
    search(app, ' pie ')
    await vi.waitFor(() => expect(app.where().query.q).toBe('pie'))
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Pie']))

    app.root.querySelector<HTMLButtonElement>('button[aria-label="Clear the search box"]')!.click()

    await vi.waitFor(() => expect(app.where().query.q).toBeUndefined())
    expect(app.input('Search recipes').value).toBe('')
    expect(titles(app.root)).toEqual(['Lentil soup', 'Barley stew', 'Pancakes'])
    expect(status(app.root)).toBe('')
  })

  it('follows the address when it changes, as back and forward do', async () => {
    const app = await open('/recipes', {
      [listPath]: answerSearch({ pie: Response.json([makeItem('p', 'Pie')]) }),
    })
    await app.router.push('/recipes?q=pie')
    await vi.waitFor(() => expect(app.input('Search recipes').value).toBe('pie'))
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Pie']))

    app.router.back()
    await vi.waitFor(() => expect(app.input('Search recipes').value).toBe(''))
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Lentil soup', 'Barley stew', 'Pancakes']))
  })

  it('says nothing matches and offers to clear the search', async () => {
    const app = await open('/recipes', { [listPath]: answerSearch({}) })
    search(app, 'zzzz')

    await vi.waitFor(() => expect(text(app.root)).toContain('No recipes match "zzzz".'))
    expect(status(app.root)).toBe('No recipes match "zzzz".')
    expect(titles(app.root)).toEqual([])
    app.root.querySelector<HTMLButtonElement>('[data-clear-filters]')!.click()

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Lentil soup', 'Barley stew', 'Pancakes']))
    expect(app.input('Search recipes').value).toBe('')
    expect(text(app.root)).not.toContain('No recipes match')
  })

  it('shows the server problem when the search is refused', async () => {
    const app = await open('/recipes', {
      [listPath]: (request) =>
        new URL(request.url).searchParams.has('q')
          ? makeProblemResponse(400, 'recipe-search-too-long', 'A search can be at most 200 characters.')
          : Response.json(everything),
    })
    search(app, 'x')
    await vi.waitFor(() => expect(text(app.root)).toContain('A search can be at most 200 characters.'))
    expect(text(app.root)).toContain('Could not search your recipes')
  })

  it('keeps the empty household state, not the no-match one, and asks for nothing', async () => {
    const app = await open('/recipes?q=zzz', { [listPath]: () => Response.json([]) })
    await app.settle()
    expect(text(app.root)).toContain('Add your first recipe')
    expect(text(app.root)).not.toContain('No recipes match')
    expect(app.root.querySelector('input[type="search"]')).toBeNull()
    expect(findAskedRequests(app.requests)).toEqual([])
  })
})

describe('searching offline', () => {
  const throwOfflineError = () => {
    throw new TypeError('Failed to fetch')
  }
  const answers = { 'GET /api/auth/me': throwOfflineError, 'GET /api/households': throwOfflineError, [listPath]: throwOfflineError }

  async function keepOnDevice() {
    const first = await open('/recipes', { [listPath]: () => Response.json(everything) })
    await first.settle()
    first.stop()
    first.root.remove()
    await writeOffline(`recipe:${householdId}:${soupId}`, soup)
    localStorage.setItem('kf-signed-in', '1')
  }

  it('searches the kept recipes by title and ingredient, ignoring case and accents, and says so', async () => {
    await keepOnDevice()
    const app = await mountRoutedApp('/recipes', answers, true)
    await vi.waitFor(() => expect(text(app.root)).toContain('Lentil soup'))

    search(app, 'FLOUR')

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Lentil soup']))
    expect(matchLines(app.root)).toEqual(['Ingredient: 1/3 cup flour'])
    expect(text(app.root)).toContain('Searching the recipes kept on this device.')
    expect(status(app.root)).toBe('1 recipe matches "FLOUR".')

    search(app, 'BARLEY')
    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Barley stew']))
    expect(matchLines(app.root)).toEqual([])
  })

  it('does not forgive a typo and says nothing matches', async () => {
    await keepOnDevice()
    const app = await mountRoutedApp('/recipes', answers, true)
    await vi.waitFor(() => expect(text(app.root)).toContain('Lentil soup'))

    search(app, 'flur')

    await vi.waitFor(() => expect(text(app.root)).toContain('No recipes match "flur".'))
    expect(text(app.root)).toContain('Searching the recipes kept on this device.')
  })

  it('also searches the device when the server fails', async () => {
    const app = await open('/recipes', {
      [listPath]: (request) =>
        new URL(request.url).searchParams.has('q') ? makeProblemResponse(503, 'down', 'Try later.') : Response.json(everything),
    })
    search(app, 'pancakes')
    await vi.waitFor(() => expect(text(app.root)).toContain('Searching the recipes kept on this device.'))
  })
})
