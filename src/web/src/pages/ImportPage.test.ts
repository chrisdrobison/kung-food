import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ImportDetail, ImportDraftDetail, ImportDraftLineDetail, NewRecipe } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup } from '@/test/recipeFakes'

const imports = `/api/households/${householdId}/imports`
const recipes = `/api/households/${householdId}/recipes`
const importId = '33333333-0000-4000-8000-000000000001'
const base = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
}
const refusal = (status: number, slug: string, detail: string) =>
  Response.json(
    { type: `urn:kungfood:problem:${slug}`, title: slug, status, detail },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  )

const pageLine = (over: Partial<ImportDraftLineDetail> = {}): ImportDraftLineDetail => ({
  text: '1 1/2 cups flour, sifted',
  quantity: { numerator: 3, denominator: 2 },
  quantityTo: null,
  unit: 'cup',
  food: 'flour',
  note: 'sifted',
  unsure: false,
  ...over,
})
const unsureLine = pageLine({ text: 'a squeeze of ??? to finish', quantity: null, unit: null, food: null, note: null, unsure: true })

const draft = (over: Partial<ImportDraftDetail> = {}): ImportDraftDetail => ({
  title: 'Buttermilk Pancakes',
  ingredientGroups: [{ name: null, lines: [pageLine(), unsureLine] }],
  stepGroups: [{ name: null, steps: ['Whisk.', 'Fry.'] }],
  notes: ['Keeps two days.'],
  yield: '4 servings',
  prepTimeSeconds: 600,
  cookTimeSeconds: null,
  totalTimeSeconds: null,
  imageUrl: null,
  author: 'Jane Cook',
  sourceUrl: 'https://recipes.example/pancakes',
  method: 'JsonLd',
  completeness: { hasName: true, hasIngredients: true, hasSteps: false, hasImage: false },
  ...over,
})

const detail = (over: Partial<ImportDetail> = {}): ImportDetail => ({
  id: importId,
  url: 'https://recipes.example/pancakes',
  state: 'Drafted',
  startedBy: cook.id,
  startedAt: '2026-12-08T10:00:00Z',
  failure: null,
  snapshot: {
    finalUrl: 'https://www.recipes.example/pancakes-final',
    fetchedAt: '2026-12-08T10:00:01Z',
    sha256: 'ab',
    contentType: 'text/html',
    sizeBytes: 10,
  },
  draft: draft(),
  ...over,
})

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, () => Response>
const mounted: App[] = []

async function open(path: string, answers: Answers = {}) {
  const app = await mountRoutedApp(path, { ...base, ...answers })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-page-heading]')?.textContent).not.toMatch(/^(Opening the import|Loading)/))
  await app.settle()
  return app
}

const later = async (app: App) => {
  await app.settle()
  await new Promise((resolve) => setTimeout(resolve, 30))
  await app.settle()
}

const text = (app: App) => app.root.textContent ?? ''
const posted = (app: App, path: string) => app.requests.filter((r) => r.method === 'POST' && new URL(r.url).pathname === path)

beforeEach(async () => {
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
})

describe('starting an import', () => {
  it('posts the address and goes to the import by its id', async () => {
    const app = await open('/recipes/import', {
      [`POST ${imports}`]: () => Response.json(detail({ state: 'Queued', draft: null, snapshot: null }), { status: 202 }),
      [`GET ${imports}/${importId}`]: () => Response.json(detail({ state: 'Queued', draft: null, snapshot: null })),
    })

    app.type(app.input('Recipe web address'), ' https://recipes.example/pancakes ')
    app.button('Import recipe').click()
    await later(app)

    expect(await posted(app, imports)[0]!.json()).toEqual({ url: 'https://recipes.example/pancakes' })
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${importId}`))
  })

  it('shows an address the server refuses on the field and moves focus there', async () => {
    const app = await open('/recipes/import', {
      [`POST ${imports}`]: () => refusal(400, 'import-url-invalid', 'Give the full address of a web page, starting with http:// or https://.'),
    })

    app.type(app.input('Recipe web address'), 'not an address')
    app.button('Import recipe').click()
    await later(app)

    const field = app.input('Recipe web address')
    expect(field.getAttribute('aria-invalid')).toBe('true')
    expect(document.activeElement).toBe(field)
    expect(text(app)).toContain('Give the full address of a web page')
    expect(app.where().fullPath).toBe('/recipes/import')
  })

  it('asks for an address when the field is empty and sends nothing', async () => {
    const app = await open('/recipes/import')

    app.button('Import recipe').click()
    await later(app)

    expect(text(app)).toContain('Paste the address of a recipe page.')
    expect(app.requests.some((r) => r.method === 'POST')).toBe(false)
  })

  it('says importing needs a connection when the server cannot be reached', async () => {
    const app = await open('/recipes/import')

    app.type(app.input('Recipe web address'), 'https://recipes.example/pancakes')
    app.button('Import recipe').click()
    await later(app)

    expect(text(app)).toContain('Importing needs a connection')
    expect(app.where().fullPath).toBe('/recipes/import')
  })
})

describe('an import in progress', () => {
  it.each([
    ['Queued', 'Waiting for the page to be fetched.'],
    ['Fetched', 'Reading the recipe from it.'],
  ] as const)('says in words that it is %s and announces it', async (state, words) => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail({ state, draft: null })),
    })

    expect(app.root.querySelector('h1')!.textContent).toBe('Importing a recipe')
    expect(app.root.querySelector('[data-progress]')!.textContent).toContain(words)
    expect(app.root.querySelector('[role="status"][aria-live="polite"]')!.textContent).toContain(words)
  })
})

describe('a draft', () => {
  const open_ = () =>
    open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(detail()) })

  it('shows the draft in the editor with the page beside it: a link that opens in a new tab, the method, the author, the notes and what is missing', async () => {
    const app = await open_()

    expect(app.input('Title').value).toBe('Buttermilk Pancakes')
    expect(app.input('Ingredient 1').value).toBe('1 1/2 cups flour, sifted')
    expect(app.input('Step 1').value).toBe('Whisk.')
    const link = app.root.querySelector<HTMLAnchorElement>('[data-source-link]')!
    expect(link.getAttribute('href')).toBe('https://www.recipes.example/pancakes-final')
    expect(link.getAttribute('target')).toBe('_blank')
    expect(link.getAttribute('rel')).toBe('noopener noreferrer')
    expect(link.textContent).toContain('Buttermilk Pancakes')
    const panel = app.root.querySelector('[data-source-panel]')!.textContent!
    expect(panel).toContain('JSON-LD')
    expect(panel).toContain('Author: Jane Cook')
    expect(panel).toContain('Keeps two days.')
    expect(panel).toContain('No steps were found on the page.')
    expect(app.root.querySelector('iframe')).toBeNull()
  })

  it('moves focus to the heading when the draft appears', async () => {
    const app = await open_()
    await vi.waitFor(() => expect(app.root.querySelector('h1')!.textContent).toBe('Review the imported recipe'))
    expect(app.root.querySelector('h1')!.getAttribute('tabindex')).toBe('-1')
  })

  it('flags the line the parser was unsure of with words and an icon, shows its original text and lets the member fill in the parts', async () => {
    const app = await open_()

    const flagged = app.root.querySelector('[data-unsure]')!
    expect(flagged.textContent).toContain('Not sure about this line')
    expect(flagged.querySelector('svg, [class*="i-lucide"], span.iconify')).not.toBeNull()
    const original = app.root.querySelector('[data-unsure] + [data-original]')!
    expect(original.textContent).toContain('a squeeze of ??? to finish')
    expect(app.root.querySelectorAll('[data-unsure]')).toHaveLength(1)

    const foods = [...app.root.querySelectorAll<HTMLInputElement>('input[name$=".food"]')]
    app.type(foods[1]!, 'lemon juice')
    await app.settle()
    expect(app.root.querySelector('[data-unsure]')).toBeNull()
  })

  it('keeps the original text of a line the parser read, on demand', async () => {
    const app = await open_()

    const details = app.root.querySelector('[data-imported-line] details')!
    expect(details.querySelector('summary')!.textContent).toContain('As written on the page')
    expect(details.querySelector('[data-original]')!.textContent).toBe('1 1/2 cups flour, sifted')
  })
})

describe('saving a reviewed draft', () => {
  it('sends the import id and the reviewed lines, then shows the new recipe', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail()),
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })
    const foods = [...app.root.querySelectorAll<HTMLInputElement>('input[name$=".food"]')]
    app.type(foods[1]!, 'lemon juice')
    await app.settle()

    app.button('Save recipe').click()
    await later(app)

    const body = (await posted(app, recipes)[0]!.json()) as NewRecipe
    expect(body.importId).toBe(importId)
    expect(body.title).toBe('Buttermilk Pancakes')
    expect(body.ingredientGroups![0]!.lines![0]).toMatchObject({
      text: '1 1/2 cups flour, sifted',
      quantity: { numerator: 3, denominator: 2 },
      unit: 'cup',
      food: 'flour',
      note: 'sifted',
    })
    expect(body.ingredientGroups![0]!.lines![1]).toMatchObject({ text: 'a squeeze of ??? to finish', food: 'lemon juice', quantity: null })
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes/new-recipe'))
  })

  it('creates nothing when the member leaves without saving', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail()),
      [`GET ${recipes}`]: () => Response.json([]),
    })

    await app.router.push('/recipes')
    await later(app)

    expect(app.requests.some((r) => r.method === 'POST')).toBe(false)
    expect(app.where().fullPath).toBe('/recipes')
  })

  it('asks before leaving a draft that was changed', async () => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(detail()) })
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
    app.type(app.input('Title'), 'Pancakes, my way')
    await app.settle()

    await app.router.push('/recipes')
    await later(app)

    expect(confirm).toHaveBeenCalled()
    expect(app.where().fullPath).toBe(`/recipes/import/${importId}`)
  })

  it('shows the refusal of a second save and keeps what was typed', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail()),
      [`POST ${recipes}`]: () => refusal(409, 'import-already-saved', 'A recipe was already saved from that import.'),
    })

    app.button('Save recipe').click()
    await later(app)

    expect(text(app)).toContain('A recipe was already saved from that import.')
    expect(app.input('Title').value).toBe('Buttermilk Pancakes')
  })
})

describe('an import that failed', () => {
  const failed = detail({
    state: 'Failed',
    draft: null,
    failure: { code: 'NothingReadable', message: 'The page was fetched, but no recipe could be read from it.' },
  })

  it('shows the reason and the address and offers to try again', async () => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(failed) })

    expect(app.root.querySelector('h1')!.textContent).toBe('This import did not work')
    expect(text(app)).toContain('The page was fetched, but no recipe could be read from it.')
    expect(text(app)).toContain('https://recipes.example/pancakes')
    expect(app.button('Try again')).toBeTruthy()
  })

  it('starts a new import of the same address and opens it', async () => {
    const next = '33333333-0000-4000-8000-000000000002'
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(failed),
      [`POST ${imports}`]: () => Response.json(detail({ id: next, state: 'Queued', draft: null, snapshot: null }), { status: 202 }),
      [`GET ${imports}/${next}`]: () => Response.json(detail({ id: next, state: 'Queued', draft: null, snapshot: null })),
    })

    app.button('Try again').click()
    await later(app)

    expect(await posted(app, imports)[0]!.json()).toEqual({ url: 'https://recipes.example/pancakes' })
    expect(app.where().fullPath).toBe(`/recipes/import/${next}`)
  })
})

describe('an import that was saved', () => {
  it('links to its recipe instead of showing the editor', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail({ state: 'Saved', draft: null, recipeId: 'saved-recipe' })),
    })

    expect(app.root.querySelector('h1')!.textContent).toBe('Already saved')
    expect(app.root.querySelector('form')).toBeNull()
    const link = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Open the recipe'))!
    expect(link.getAttribute('href')).toBe('/recipes/saved-recipe')
  })
})

describe('an import that was undone', () => {
  const undone = detail({ state: 'Undone', draft: null, snapshot: null, undoneAt: '2026-12-08T11:00:00Z' })

  it('says what was undone and when, and shows the address and no editor', async () => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(undone) })

    expect(app.root.querySelector('h1')!.textContent).toBe('Import undone')
    expect(app.root.querySelector('form')).toBeNull()
    expect(app.root.querySelector('[data-undone]')!.textContent).toContain('The recipe saved from this import and the saved copy of the page were removed on')
    expect(app.root.querySelector('time')!.getAttribute('datetime')).toBe('2026-12-08T11:00:00Z')
    expect(text(app)).toContain('https://recipes.example/pancakes')
  })

  it('starts a new import of the same address with Import again and opens it', async () => {
    const next = '33333333-0000-4000-8000-000000000002'
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(undone),
      [`POST ${imports}`]: () => Response.json(detail({ id: next, state: 'Queued', draft: null, snapshot: null }), { status: 202 }),
      [`GET ${imports}/${next}`]: () => Response.json(detail({ id: next, state: 'Queued', draft: null, snapshot: null })),
    })

    app.button('Import again').click()
    await later(app)

    expect(await posted(app, imports)[0]!.json()).toEqual({ url: 'https://recipes.example/pancakes' })
    expect(app.where().fullPath).toBe(`/recipes/import/${next}`)
  })
})

describe('an import that cannot be opened', () => {
  it('says there is none at an address the server does not know', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => refusal(404, 'no-such-import', 'There is no import with that id in this household.'),
    })

    expect(app.root.querySelector('h1')!.textContent).toBe('Import not found')
  })

  it('says importing needs a connection when the server cannot be reached, and offers to try again', async () => {
    const app = await open(`/recipes/import/${importId}`)

    expect(app.root.querySelector('h1')!.textContent).toBe('Importing needs a connection')
    expect(app.button('Try again')).toBeTruthy()
  })
})
