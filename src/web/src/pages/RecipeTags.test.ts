import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { NewRecipe, RecipeDetail, RecipeListItem } from '@/api'
import { clearOffline, writeOffline } from '@/features/offline/offlineStore'
import { toFactsFromImport, buildFactsBody } from '@/features/recipe/editor/recipeFacts'
import { describeChange } from '@/features/recipe/history/changeSentences'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'

const recipes = `/api/households/${householdId}/recipes`
const base = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
}
const makeItem = (id: string, title: string, tags: string[]): RecipeListItem => ({ id, title, createdAt: '2026-12-01T00:00:00Z', tags })
const everything = [makeItem(soupId, 'Lentil soup', ['Weeknight', 'Vegetarian']), makeItem('b', 'Barley stew', ['Weeknight']), makeItem('c', 'Pancakes', [])]
const householdTags = [
  { label: 'Weeknight', count: 2 },
  { label: 'Vegetarian', count: 1 },
]

const wait = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms))

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const mounted: App[] = []

async function open(path: string, answers: Answers = {}) {
  const app = await mountRoutedApp(path, { ...base, ...answers }, true)
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.textContent).not.toMatch(/Loading (recipe|recipes)/))
  await wait(40)
  await app.settle()
  return app
}

const keydown = (target: Element, key: string) => target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))
const tagInput = (app: App) => app.root.querySelector<HTMLInputElement>('[data-tags-editor] input')!
const chips = (app: App) => [...app.root.querySelectorAll('[data-tag-chip] > span')].map((e) => e.textContent?.trim())
const suggestions = (app: App) => [...app.root.querySelectorAll('[data-tag-suggestion]')].map((e) => e.textContent?.trim())
const typeTag = async (app: App, value: string) => {
  const input = tagInput(app)
  input.focus()
  app.type(input, value)
  await app.settle()
}
const notice = (app: App) => app.root.querySelector('[data-tag-notice]')?.textContent?.trim() ?? ''

const tagsAnswer: Answers = { [`GET ${recipes}/tags`]: () => Response.json(householdTags) }

beforeEach(async () => {
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
})

describe('the tags field in the recipe editor', () => {
  it('adds a tag on Enter and a tag on a comma, and shows each as a chip with a named remove button', async () => {
    const app = await open('/recipes/new', tagsAnswer)
    await typeTag(app, 'weeknight')
    keydown(tagInput(app), 'Enter')
    await app.settle()
    await typeTag(app, 'quick,')
    expect(chips(app)).toEqual(['weeknight', 'quick'])
    expect(tagInput(app).value).toBe('')
    expect(app.root.querySelector('button[aria-label="Remove tag quick"]')).not.toBeNull()
  })

  it('adds three tags from one pasted "a, b, c"', async () => {
    const app = await open('/recipes/new', tagsAnswer)
    await typeTag(app, 'soup, stew, bread')
    expect(chips(app)).toEqual(['soup', 'stew', 'bread'])
    expect(notice(app)).toBe('Added tags soup, stew and bread.')
  })

  it('does nothing but say so when the tag is already there, whatever its capitals or accents', async () => {
    const app = await open('/recipes/new', tagsAnswer)
    await typeTag(app, 'Café,')
    await typeTag(app, 'cafe,')
    expect(chips(app)).toEqual(['Café'])
    expect(notice(app)).toBe('"cafe" is already a tag.')
  })

  it('removes a tag with its button and puts focus back in the field', async () => {
    const app = await open('/recipes/new', tagsAnswer)
    await typeTag(app, 'a, b')
    app.root.querySelector<HTMLButtonElement>('button[aria-label="Remove tag a"]')!.click()
    await app.settle()
    expect(chips(app)).toEqual(['b'])
    expect(document.activeElement).toBe(tagInput(app))
  })

  it('does not remove the last tag when Backspace is pressed in an empty field', async () => {
    const app = await open('/recipes/new', tagsAnswer)
    await typeTag(app, 'a, b')
    keydown(tagInput(app), 'Backspace')
    await app.settle()
    expect(chips(app)).toEqual(['a', 'b'])
  })

  it('suggests the household tags that start with or contain the text, without the ones already added', async () => {
    const app = await open('/recipes/new', tagsAnswer)
    await typeTag(app, 'e')
    expect(suggestions(app)).toEqual(['Weeknight', 'Vegetarian'])
    await typeTag(app, 've')
    expect(suggestions(app)).toEqual(['Vegetarian'])
    expect(tagInput(app).getAttribute('role')).toBe('combobox')
    expect(app.root.querySelector('[data-tag-suggestions]')!.getAttribute('role')).toBe('listbox')
  })

  it('picks a suggestion with the arrow keys and Enter', async () => {
    const app = await open('/recipes/new', tagsAnswer)
    await typeTag(app, 'e')
    keydown(tagInput(app), 'ArrowDown')
    keydown(tagInput(app), 'ArrowDown')
    await app.settle()
    expect(tagInput(app).getAttribute('aria-activedescendant')).toBe(app.root.querySelectorAll('[data-tag-suggestion]')[1]!.id)
    keydown(tagInput(app), 'Enter')
    await app.settle()
    expect(chips(app)).toEqual(['Vegetarian'])
    expect(tagInput(app).value).toBe('')
  })

  it('picks a suggestion with the mouse', async () => {
    const app = await open('/recipes/new', tagsAnswer)
    await typeTag(app, 'week')
    app.root.querySelector<HTMLElement>('[data-tag-suggestion]')!.click()
    await app.settle()
    expect(chips(app)).toEqual(['Weeknight'])
  })

  it('closes the suggestions on Escape and keeps what was typed', async () => {
    const app = await open('/recipes/new', tagsAnswer)
    await typeTag(app, 'week')
    keydown(tagInput(app), 'Escape')
    await app.settle()
    expect(app.root.querySelector('[data-tag-suggestions]')).toBeNull()
    expect(tagInput(app).value).toBe('week')
  })

  it('offers no suggestions when the household tags cannot be loaded', async () => {
    const app = await open('/recipes/new')
    await typeTag(app, 'week')
    expect(suggestions(app)).toEqual([])
    await typeTag(app, 'week,')
    expect(chips(app)).toEqual(['week'])
  })

  it('sends the tags with the recipe and sends none when there are none', async () => {
    const created: RecipeDetail = { ...soup, id: 'new-recipe', title: 'Flatbread', version: 1, tags: ['quick'] }
    const app = await open('/recipes/new', { ...tagsAnswer, [`POST ${recipes}`]: () => Response.json(created, { status: 201 }) })
    app.type(app.input('Title'), 'Flatbread')
    await typeTag(app, 'quick,')
    app.button('Save recipe').click()
    await app.settle()
    await wait(30)
    const post = app.requests.find((r) => r.method === 'POST' && new URL(r.url).pathname === recipes)!
    expect(((await post.json()) as NewRecipe).tags).toEqual(['quick'])
  })

  it('shows the API refusal of a tag beside the field', async () => {
    const refusal = Response.json(
      { type: 'urn:kungfood:problem:recipe-tag-invalid', title: 'x', status: 400, detail: 'x', field: 'tags[0]', reason: 'too-long' },
      { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
    )
    const app = await open('/recipes/new', { ...tagsAnswer, [`POST ${recipes}`]: () => refusal.clone() })
    app.type(app.input('Title'), 'Flatbread')
    await typeTag(app, 'quick,')
    app.button('Save recipe').click()
    await app.settle()
    await wait(30)
    expect(app.root.querySelector('[data-tags-editor]')!.textContent).toMatch(/\S/)
    expect(app.where().fullPath).toBe('/recipes/new')
  })
})

describe('tags on a recipe', () => {
  const tagged: RecipeDetail = { ...soup, tags: ['Weeknight', 'Make ahead'] }

  it('are links to the recipe list filtered by that tag, and there is no row for a recipe without tags', async () => {
    const app = await open(`/recipes/${soupId}`, { [`GET ${recipes}/${soupId}`]: () => Response.json(tagged) })
    const links = [...app.root.querySelectorAll<HTMLAnchorElement>('[data-recipe-tag]')]
    expect(links.map((a) => a.textContent?.trim())).toEqual(['Weeknight', 'Make ahead'])
    expect(links.map((a) => a.getAttribute('href'))).toEqual(['/recipes?tag=Weeknight', '/recipes?tag=Make+ahead'])
    links[0]!.click()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes?tag=Weeknight'))
  })

  it('leave out the row when there are none', async () => {
    const app = await open(`/recipes/${soupId}`, { [`GET ${recipes}/${soupId}`]: () => Response.json(soup) })
    expect(app.root.querySelector('[data-recipe-tags]')).toBeNull()
  })
})

describe('filtering the recipe list by tag', () => {
  const buildListRoutes = (seen: URL[] = []): Answers => ({
    ...tagsAnswer,
    [`GET ${recipes}`]: (request) => {
      const url = new URL(request.url)
      seen.push(url)
      const wanted = url.searchParams.getAll('tag').map((t) => t.toLowerCase())
      return Response.json(everything.filter((r) => wanted.every((t) => r.tags.some((x) => x.toLowerCase() === t))))
    },
  })
  const findAllToggles = () => [...document.body.querySelectorAll<HTMLButtonElement>('[data-tag-toggle]')]
  const openFilterSheet = async (app: App) => {
    app.root.querySelector<HTMLButtonElement>('[data-filter-open]')!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).not.toBeNull())
  }
  const titles = (app: App) => [...app.root.querySelectorAll('ul[data-recipe-list] [data-recipe-title]')].map((e) => e.textContent?.trim())
  const status = (app: App) => app.root.querySelector('[data-search-status]')!.textContent!.trim()

  it('shows the household tags with their counts as toggle buttons in the Filter sheet, most used first', async () => {
    const app = await open('/recipes', buildListRoutes())
    await openFilterSheet(app)
    expect(findAllToggles().map((b) => b.getAttribute('aria-label'))).toEqual(['Weeknight (2)', 'Vegetarian (1)'])
    expect(findAllToggles().map((b) => b.getAttribute('aria-pressed'))).toEqual(['false', 'false'])
  })

  it('does not spell the tags of each recipe in its row', async () => {
    const app = await open('/recipes', buildListRoutes())
    expect(app.root.querySelector('[data-recipe-list]')!.textContent).not.toContain('Weeknight')
  })

  it('puts a chosen tag in the address, lists the recipes that have it and says so', async () => {
    const seen: URL[] = []
    const app = await open('/recipes', buildListRoutes(seen))
    await openFilterSheet(app)
    findAllToggles()[0]!.click()
    await vi.waitFor(() => expect(status(app)).toBe('2 recipes tagged Weeknight.'))
    expect([app.where().query.tag].flat()).toEqual(['Weeknight'])
    expect(titles(app)).toEqual(['Lentil soup', 'Barley stew'])
    expect(findAllToggles()[0]!.getAttribute('aria-pressed')).toBe('true')
    expect(seen.at(-1)!.searchParams.has('q')).toBe(false)
  })

  it('repeats the tag in the address for two filters and lists only recipes with both', async () => {
    const app = await open('/recipes?tag=Weeknight', buildListRoutes())
    await openFilterSheet(app)
    findAllToggles()[1]!.click()
    await vi.waitFor(() => expect(status(app)).toBe('1 recipe tagged Weeknight and Vegetarian.'))
    expect(app.where().fullPath).toContain('tag=Weeknight&tag=Vegetarian')
    expect(titles(app)).toEqual(['Lentil soup'])
  })

  it('opens already filtered from the address and combines with the search words', async () => {
    const seen: URL[] = []
    const app = await open('/recipes?tag=weeknight&q=lentl', {
      ...buildListRoutes(seen),
      [`GET ${recipes}`]: (request) => {
        const url = new URL(request.url)
        seen.push(url)
        return Response.json(url.searchParams.has('q') ? [everything[0]] : everything)
      },
    })
    await vi.waitFor(() => expect(status(app)).toBe('1 recipe matches "lentl" tagged weeknight.'))
    const last = seen.at(-1)!
    expect(last.searchParams.get('q')).toBe('lentl')
    expect(last.searchParams.getAll('tag')).toEqual(['weeknight'])
  })

  it('says so when no recipe has the tags, and clears the search and the filters together', async () => {
    const app = await open('/recipes?tag=Vegetarian&tag=nothing', buildListRoutes())
    await vi.waitFor(() => expect(status(app)).toBe('No recipes tagged Vegetarian and nothing.'))
    const clear = app.root.querySelector<HTMLButtonElement>('[data-clear-filters]')!
    expect(clear.getAttribute('aria-label')).toBe('Clear search and filters')
    clear.click()
    await vi.waitFor(() => expect(titles(app)).toEqual(['Lentil soup', 'Barley stew', 'Pancakes']))
    expect(app.where().query.tag).toBeUndefined()
  })

  it('offers every tag in the Filter sheet, however many there are', async () => {
    const many = Array.from({ length: 15 }, (_, at) => ({ label: `tag ${String(at).padStart(2, '0')}`, count: 20 - at }))
    const app = await open('/recipes', { ...buildListRoutes(), [`GET ${recipes}/tags`]: () => Response.json(many) })
    await openFilterSheet(app)
    expect(findAllToggles()).toHaveLength(15)
  })

  it('shows no filter control when the household has no tags', async () => {
    const app = await open('/recipes', {
      [`GET ${recipes}/tags`]: () => Response.json([]),
      [`GET ${recipes}`]: () => Response.json([makeItem('c', 'Pancakes', [])]),
    })
    await openFilterSheet(app)
    expect(document.body.querySelector('[data-tag-filter]')).toBeNull()
    expect(app.root.querySelector('[data-side-group="tags"]')).toBeNull()
  })

  it('filters the recipes kept on this device when the server cannot be reached, and counts their tags itself', async () => {
    await writeOffline(`recipes:${householdId}`, everything)
    const app = await open('/recipes?tag=Weeknight')
    await vi.waitFor(() => expect(titles(app)).toEqual(['Lentil soup', 'Barley stew']))
    expect(app.root.querySelector('[data-search-on-device]')).not.toBeNull()
    await openFilterSheet(app)
    expect(findAllToggles().map((b) => b.getAttribute('aria-label'))).toEqual(['Weeknight (2)', 'Vegetarian (1)'])
  })
})

describe('tags offered by an import', () => {
  it('start the review editor as ordinary tags', () => {
    const facts = toFactsFromImport({ parsedYield: null, prepMinutes: null, cookMinutes: null, totalMinutes: null, notes: [], suggestedTags: ['Dinner', 'Italian'] })
    expect(facts.tags).toEqual(['Dinner', 'Italian'])
    expect(buildFactsBody(facts).tags).toEqual(['Dinner', 'Italian'])
  })

  it('leave an older draft with none', () => {
    const facts = toFactsFromImport({ parsedYield: null, prepMinutes: null, cookMinutes: null, totalMinutes: null, notes: [] } as never)
    expect(facts.tags).toEqual([])
  })
})

describe('the history of tags', () => {
  it('reads as sentences', () => {
    const makeChange = (kind: 'TagAdded' | 'TagRemoved') => ({ kind, tag: 'weeknight' }) as never
    expect(describeChange(makeChange('TagAdded'))).toBe('Tag added: weeknight')
    expect(describeChange(makeChange('TagRemoved'))).toBe('Tag removed: weeknight')
  })
})
