import 'fake-indexeddb/auto'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ImportDetail, ImportDraftDetail, ImportFailureCode, ImportDraftLineDetail, NewRecipe } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pressAndWait } from '@/test/pressAndWait'
import { household, householdId, soup } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const imports = `/api/households/${householdId}/imports`
const recipes = `/api/households/${householdId}/recipes`
const importId = '33333333-0000-4000-8000-000000000001'
const base = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
}
const makeRefusalResponse = (status: number, slug: string, detail: string) =>
  Response.json(
    { type: `urn:kungfood:problem:${slug}`, title: slug, status, detail },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  )

const makePageLine = (over: Partial<ImportDraftLineDetail> = {}): ImportDraftLineDetail => ({
  text: '1 1/2 cups flour, sifted',
  quantity: { numerator: 3, denominator: 2 },
  quantityTo: null,
  unit: 'cup',
  food: 'flour',
  note: 'sifted',
  unsure: false,
  suggestedByAi: false,
  doubtful: false,
  ...over,
})
const unsureLine = makePageLine({ text: 'a squeeze of ??? to finish', quantity: null, unit: null, food: null, note: null, unsure: true })

const makeDraft = (over: Partial<ImportDraftDetail> = {}): ImportDraftDetail => ({
  title: 'Buttermilk Pancakes',
  ingredientGroups: [{ name: null, lines: [makePageLine(), unsureLine] }],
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
  aiFilled: { title: false, ingredients: false, steps: false },
  needsAiReview: false,
  ...over,
})

/** A draft of a text, a file or a scan: nothing reads a yield or times from those. */
const makeUnstructuredDraft = (over: Partial<ImportDraftDetail> = {}) => makeDraft({ yield: null, prepTimeSeconds: null, sourceUrl: null, ...over })

const makeDetail = (over: Partial<ImportDetail> = {}): ImportDetail => ({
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
  draft: makeDraft(),
  duplicates: [],
  ...over,
})

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, () => Response>
const mounted: App[] = []

let viewport: ReturnType<typeof stubViewport>

async function open(path: string, answers: Answers = {}, width = 1280) {
  viewport = stubViewport(width)
  const app = await mountRoutedApp(path, { ...base, ...answers })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-page-heading]')?.textContent).not.toMatch(/^(Opening the import|Loading)/))
  await app.settle()
  return app
}

const text = (app: App) => app.root.textContent ?? ''
const posted = (app: App, path: string) => app.requests.filter((r) => r.method === 'POST' && new URL(r.url).pathname === path)

// Starting an import and saving a draft open these pages; their first load can take longer than a wait allows.
beforeAll(() => Promise.all([import('./ImportPage.vue'), import('./RecipePage.vue')]))

beforeEach(async () => {
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('an import of a file', () => {
  const makeFileImport = (over: Partial<ImportDetail> = {}) =>
    makeDetail({ kind: 'File', url: null, fileName: 'stew.pdf', snapshot: null, text: 'Stew\n\nIngredients\n1 cup flour', ...over })
  const openImportView = (over: Partial<ImportDetail> = {}) =>
    open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeFileImport(over)) })

  it.each([
    ['Queued', 'Reading the file. A scan or photo is read by AI, which takes longer.'],
    ['Fetched', 'Reading the recipe from the file.'],
  ] as const)('says in words that it is %s', async (state, words) => {
    const app = await openImportView({ state, draft: null })

    expect(app.root.querySelector('[data-progress]')!.textContent).toContain(words)
    expect(text(app)).toContain('stew.pdf')
  })

  it('shows the file name and its text beside the draft, and labels the lines "From the file"', async () => {
    const app = await openImportView({ draft: makeUnstructuredDraft({ method: 'DocumentText', sourceUrl: null }) })

    const panel = app.root.querySelector('[data-source-panel]')!
    expect(panel.querySelector('h2')!.textContent).toBe("The file's text")
    expect(panel.querySelector('[data-source-file]')!.textContent).toBe('stew.pdf')
    expect(panel.querySelector('[data-source-method]')).toBeNull()
    const region = panel.querySelector('[data-pasted-text]')!
    expect(region.getAttribute('aria-label')).toBe('The text taken from the file')
    expect(region.getAttribute('tabindex')).toBe('0')
    expect(region.textContent).toContain('1 cup flour')
    expect(panel.querySelector('[data-source-gaps] li')!.textContent).toBe('Instructions')
    expect(panel.querySelector('[data-source-gaps] h3')!.textContent).toBe('Not found in the file')
    expect(app.root.querySelector('[role="status"]')!.textContent).toContain("Check it against the file's text, then save it.")
  })

  it('shows a Paprika draft with its tags and the recipe beside it', async () => {
    const app = await openImportView({
      fileName: 'library.paprikarecipes',
      text: 'Lentil Soup\n\nIngredients\n2 cups red lentils',
      draft: makeDraft({ method: 'PaprikaFile', sourceUrl: null, suggestedTags: ['Soups', 'Weeknight'] }),
    })

    const panel = app.root.querySelector('[data-source-panel]')!
    expect(panel.querySelector('[data-source-facts] h3')!.textContent).toBe('Also in the file')
    expect(panel.querySelector('[data-source-file]')!.textContent).toBe('library.paprikarecipes')
    expect(panel.querySelector('[data-source-method]')).toBeNull()
    expect(panel.querySelector('[data-pasted-text]')!.textContent).toContain('2 cups red lentils')
    expect([...app.root.querySelectorAll('[data-tag-chip] > span')].map((chip) => chip.textContent?.trim())).toEqual(['Soups', 'Weeknight'])
    expect(app.root.querySelector('[data-import-source]')!.textContent).not.toContain('AI')
  })

  it('shows a draft read from a scanned PDF with the file name, no text pane, no picture and the AI notice', async () => {
    const app = await openImportView({
      fileName: 'card.pdf',
      sourcePictures: 0,
      text: null,
      draft: makeUnstructuredDraft({ method: 'ImageRead', sourceUrl: null, aiFilled: { title: true, ingredients: true, steps: true }, needsAiReview: true }),
    })

    const panel = app.root.querySelector('[data-source-panel]')!
    expect(panel.querySelector('h2')!.textContent).toBe('The file')
    expect(panel.querySelector('[data-source-file]')!.textContent).toBe('card.pdf')
    expect(panel.querySelector('img')).toBeNull()
    expect(panel.querySelector('[data-source-method]')).toBeNull()
    expect(panel.querySelector('[data-pasted-text]')).toBeNull()
    expect(panel.querySelector('[data-source-facts]')).toBeNull()
    expect(app.root.querySelector('[data-import-source]')!.textContent).toContain('Read from your file by AI.')
    expect(app.root.querySelector('[data-ai-mark="steps"]')!.textContent).toContain('Read by AI')
    expect(app.root.querySelector('[role="status"]')!.textContent).toContain('Check it against your file')
  })

  it.each([
    ['NeedsModel', 'A photo or a scan is read by an AI model, and that model is not available right now.'],
    ['TooManyPages', 'This scan has more than 10 pages.'],
  ] as const)('shows the plain reason when a file fails as %s', async (code, message) => {
    const app = await openImportView({ state: 'Failed', draft: null, fileName: 'card.jpg', failure: { code, message } })

    expect(text(app)).toContain(message)
    expect(text(app)).toContain('card.jpg')
    expect(app.button('Try again')).toBeUndefined()
  })

  it('shows the file name as text, never as markup', async () => {
    const app = await openImportView({ fileName: '<img src=x>.pdf', draft: makeUnstructuredDraft({ method: 'DocumentText', sourceUrl: null }) })

    expect(app.root.querySelector('[data-source-file]')!.textContent).toBe('<img src=x>.pdf')
    expect(app.root.querySelector('[data-source-panel] img')).toBeNull()
  })

  it('says in the unsplit notice, for a file too, that all the text is in the first step', async () => {
    const app = await openImportView({ draft: makeUnstructuredDraft({ method: 'DocumentText', sourceUrl: null, unsplit: true }) })

    expect(app.root.querySelector('[data-unsplit-notice]')!.textContent).toContain('No Ingredients or Instructions heading was found, so all the text is in the first step.')
  })

  it('shows why it failed and offers Choose another file in place of Try again', async () => {
    const app = await openImportView({
      state: 'Failed',
      draft: null,
      failure: { code: 'NoTextLayer', message: 'This PDF has no text that can be selected. It may be a scan.' },
    })

    expect(text(app)).toContain('This PDF has no text that can be selected.')
    expect(text(app)).toContain('stew.pdf')
    const link = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Choose another file'))!
    expect(link.getAttribute('href')).toBe('/recipes/import?source=file')
    expect(app.button('Try again')).toBeUndefined()
    expect(app.button('Import another address')).toBeUndefined()
  })

  it('says which file a saved import came from', async () => {
    const app = await openImportView({ state: 'Saved', draft: null, recipeId: 'saved-recipe' })

    expect(text(app)).toContain('From the file stew.pdf.')
  })

  it('offers Choose the file again when its recipe was deleted', async () => {
    const app = await openImportView({ state: 'RecipeDeleted', draft: null, recipeDeletedAt: '2026-12-08T11:00:00Z' })

    const link = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Choose the file again'))!
    expect(link.getAttribute('href')).toBe('/recipes/import?source=file')
    expect(app.button('Import again')).toBeUndefined()
  })
})

describe('an import in progress', () => {
  it.each([
    ['Queued', 'Waiting for the page to be fetched.'],
    ['Fetched', 'Reading the recipe from it.'],
  ] as const)('says in words that it is %s and announces it', async (state, words) => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ state, draft: null })),
    })

    expect(app.root.querySelector('h1')!.textContent).toBe('Importing a recipe')
    expect(app.root.querySelector('[data-progress]')!.textContent).toContain(words)
    expect(app.root.querySelector('[role="status"][aria-live="polite"]')!.textContent).toContain(words)
  })
})

/** Opens the ingredient line or step at this place, counted from 1. */
async function openItemAt(app: App, list: 'ingredient' | 'step', place = 1) {
  const rows = app.root.querySelectorAll<HTMLButtonElement>(`[data-editor-list="${list}"] li [data-row]`)
  rows[place - 1]!.click()
  await app.settle()
}

describe('a draft', () => {
  const openDraft = () =>
    open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeDetail()) })

  it('shows the draft in the editor with the page beside it: its host, a link that opens in a new tab, the author and what it did not say', async () => {
    const app = await openDraft()

    expect(app.input('Title').value).toBe('Buttermilk Pancakes')
    await openItemAt(app, 'ingredient')
    expect(app.input('Ingredient 1').value).toBe('1 1/2 cups flour, sifted')
    await openItemAt(app, 'step')
    expect(app.input('Step 1').value).toBe('Whisk.')
    const link = app.root.querySelector<HTMLAnchorElement>('[data-source-link]')!
    expect(link.getAttribute('href')).toBe('https://www.recipes.example/pancakes-final')
    expect(link.getAttribute('target')).toBe('_blank')
    expect(link.getAttribute('rel')).toBe('noopener noreferrer')
    expect(link.textContent).toContain('Open the page')
    const panel = app.root.querySelector('[data-source-panel]')!
    expect(panel.querySelector('h2')!.textContent).toBe('The page')
    expect(panel.textContent).toContain('recipes.example')
    expect(panel.textContent).toContain('By Jane Cook')
    expect(panel.textContent).not.toContain('JSON-LD')
    expect(panel.textContent).not.toContain('Keeps two days.')
    expect(panel.querySelector('[data-source-facts]')!.textContent).toContain('4 servings')
    expect(panel.querySelector('[data-source-gaps] h3')!.textContent).toBe("The page didn't say")
    expect([...panel.querySelectorAll('[data-source-gaps] li')].map((li) => li.textContent)).toEqual(['Instructions', 'Cook time'])
    expect(app.root.querySelector('iframe')).toBeNull()
  })

  it('has no "did not say" heading for a page that gave everything', async () => {
    const complete = makeDraft({ completeness: { hasName: true, hasIngredients: true, hasSteps: true, hasImage: false }, cookTimeSeconds: 900, cookMinutes: 15 })
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ draft: complete })) })

    expect(app.root.querySelector('[data-source-panel]')).not.toBeNull()
    expect(app.root.querySelector('[data-source-gaps]')).toBeNull()
  })

  const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  const confirmRetry = async (app: App) => {
    app.button('Retry with AI').click()
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    await pressAndWait(dialog()!.querySelector<HTMLButtonElement>('[data-retry-with-ai-confirm]')!)
  }

  it('has AI read the page again on request and shows the new draft in place of the edited one', async () => {
    let read = false
    const again = makeDraft({
      ingredientGroups: [{ name: 'Batter', lines: [makePageLine()] }],
      aiFilled: { title: false, ingredients: true, steps: true },
      needsAiReview: true,
    })
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail(read ? { draft: again } : {})),
      [`POST ${imports}/${importId}/ai-reading`]: () => {
        read = true
        return new Response(null, { status: 204 })
      },
    })
    await openItemAt(app, 'ingredient')
    app.type(app.input('Ingredient 1'), 'something else')

    await confirmRetry(app)

    await vi.waitFor(() => expect(app.root.querySelector('[aria-label="Edit heading Batter"]')).not.toBeNull())
    await openItemAt(app, 'ingredient')
    expect(app.input('Ingredient 1').value).toBe('1 1/2 cups flour, sifted')
    expect(app.root.querySelector('[data-import-source]')!.textContent).toContain('AI filled in part of this recipe.')
  })

  it('says why AI could not read the page again and keeps what the member changed', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail()),
      [`POST ${imports}/${importId}/ai-reading`]: () => makeRefusalResponse(503, 'model-unavailable', 'No model is available right now.'),
    })
    await openItemAt(app, 'ingredient')
    app.type(app.input('Ingredient 1'), 'something else')

    await confirmRetry(app)

    await expectToast('No model is available right now.')
    expect(app.input('Ingredient 1').value).toBe('something else')
  })

  it('offers no AI retry for a scan, which AI has read already', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ draft: makeUnstructuredDraft({ method: 'ImageRead' }) })),
    })

    expect(app.button('Retry with AI')).toBeUndefined()
  })

  it('moves focus to the heading when the draft appears', async () => {
    const app = await openDraft()
    await vi.waitFor(() => expect(app.root.querySelector('h1')!.textContent).toBe('New recipe'))
    expect(app.root.querySelector('h1')!.getAttribute('tabindex')).toBe('-1')
  })

  it('says where the draft was read from and how many lines to check', async () => {
    const app = await openDraft()

    expect(app.root.querySelector('[data-import-source]')!.textContent).toContain('Read from recipes.example.')
    expect(app.root.querySelector('[data-lines-to-check]')!.textContent!.trim()).toBe('1 line to check.')
    app.root.querySelector<HTMLButtonElement>('[data-lines-to-check]')!.click()
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Edit a squeeze of ??? to finish')
  })

  it('shows the line the parser was unsure of with its original text, and opens it with its parts to fill in', async () => {
    const app = await openDraft()

    const flagged = app.root.querySelector('[data-line-to-check="unsure"]')!
    expect(flagged.querySelector('[data-original]')!.textContent).toContain('a squeeze of ??? to finish')
    expect(app.root.querySelectorAll('[data-line-to-check]')).toHaveLength(1)

    await openItemAt(app, 'ingredient', 2)
    expect(app.root.querySelectorAll('[data-parts]')).toHaveLength(1)
    app.type(app.input('Food'), 'lemon juice')
    await app.settle()
    expect(app.root.querySelector('[data-line-to-check]')).toBeNull()
    expect(app.root.querySelector('[data-lines-to-check]')).toBeNull()
  })

  it('takes a doubtful line off the list when it looks right', async () => {
    const doubtful = makePageLine({ text: 'juice of ½ lemon', quantity: null, unit: null, food: 'juice of ½ lemon', note: null, doubtful: true })
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ draft: makeDraft({ ingredientGroups: [{ name: null, lines: [makePageLine(), doubtful] }] }) })),
    })

    expect(app.root.querySelector('[data-line-to-check="doubtful"] [data-original]')!.textContent).toContain('juice of ½ lemon')
    app.root.querySelector<HTMLButtonElement>('button[aria-label="Looks right: juice of ½ lemon"]')!.click()
    await app.settle()
    expect(app.root.querySelector('[data-line-to-check]')).toBeNull()
  })

  it('keeps the original text of a line the parser read, shown when the line is open', async () => {
    const app = await openDraft()
    expect(app.root.querySelector('[data-imported-line] [data-original]')!.textContent).not.toContain('flour')

    await openItemAt(app, 'ingredient')

    const source = app.root.querySelector('[data-open-item] [data-imported-line]')!
    expect(source.textContent).toContain('Page: “1 1/2 cups flour, sifted”')
  })
})

describe('saving a reviewed draft', () => {
  it('sends the import id and the reviewed lines, then shows the new recipe', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail()),
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })
    await openItemAt(app, 'ingredient', 2)
    app.type(app.input('Food'), 'lemon juice')
    await app.settle()

    await pressAndWait(app.button('Save recipe'))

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
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail()),
      [`GET ${recipes}`]: () => Response.json([]),
    })

    await app.router.push('/recipes')
    await app.settle()

    expect(app.requests.some((r) => r.method === 'POST')).toBe(false)
    expect(app.where().fullPath).toBe('/recipes')
  })

  it('asks before leaving a draft that was changed', async () => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeDetail()) })
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
    app.type(app.input('Title'), 'Pancakes, my way')
    await app.settle()

    await app.router.push('/recipes')
    await app.settle()

    expect(confirm).toHaveBeenCalled()
    expect(app.where().fullPath).toBe(`/recipes/import/${importId}`)
  })

  it('shows the refusal of a second save and keeps what was typed', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail()),
      [`POST ${recipes}`]: () => makeRefusalResponse(409, 'import-already-saved', 'A recipe was already saved from that import.'),
    })

    await pressAndWait(app.button('Save recipe'))

    expect(text(app)).toContain('A recipe was already saved from that import.')
    expect(app.input('Title').value).toBe('Buttermilk Pancakes')
  })
})

describe('an import that failed', () => {
  const failed = makeDetail({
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
      [`POST ${imports}`]: () => Response.json(makeDetail({ id: next, state: 'Queued', draft: null, snapshot: null }), { status: 202 }),
      [`GET ${imports}/${next}`]: () => Response.json(makeDetail({ id: next, state: 'Queued', draft: null, snapshot: null })),
    })

    await pressAndWait(app.button('Try again'))

    expect(await posted(app, imports)[0]!.json()).toEqual({ url: 'https://recipes.example/pancakes' })
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${next}`))
  })
})

describe('an import of a web address that failed where the bookmark helps', () => {
  const makeFailedImport = (code: ImportFailureCode, over: Partial<ImportDetail> = {}) =>
    makeDetail({ state: 'Failed', draft: null, failure: { code, message: 'It failed.' }, ...over })
  const hint = (app: App) => app.root.querySelector('[data-import-bookmark-hint]')

  it.each(['BadStatus', 'Unreachable', 'TimedOut'] as const)('points to the bookmark after %s', async (code) => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeFailedImport(code)) })

    expect(hint(app)!.textContent!.replace(/\s+/g, ' ').trim()).toBe('Open the page yourself and use the bookmark.')
    expect(hint(app)!.querySelector('a')!.getAttribute('href')).toBe('/recipes/import#bookmark')
  })

  it.each(['NothingReadable', 'BlockedAddress', 'TooLarge', 'NotAWebPage'] as const)('does not after %s', async (code) => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeFailedImport(code)) })

    expect(hint(app)).toBeNull()
  })

  it('does not for a file or pasted text that failed', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeFailedImport('Unreachable', { kind: 'Text', url: null })),
    })

    expect(hint(app)).toBeNull()
  })
})

describe('an import that was saved', () => {
  it('links to its recipe instead of showing the editor', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ state: 'Saved', draft: null, recipeId: 'saved-recipe' })),
    })

    expect(app.root.querySelector('h1')!.textContent).toBe('Already saved')
    expect(app.root.querySelector('form')).toBeNull()
    const link = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Open the recipe'))!
    expect(link.getAttribute('href')).toBe('/recipes/saved-recipe')
  })
})

describe('an import whose recipe was deleted', () => {
  const undone = makeDetail({ state: 'RecipeDeleted', draft: null, snapshot: null, recipeDeletedAt: '2026-12-08T11:00:00Z' })

  it('says the recipe was deleted, and shows the address and no editor', async () => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(undone) })

    expect(app.root.querySelector('h1')!.textContent).toBe('Recipe deleted')
    expect(app.root.querySelector('form')).toBeNull()
    expect(app.root.querySelector('[data-recipe-deleted]')).not.toBeNull()
    expect(text(app)).toContain('https://recipes.example/pancakes')
  })

  it('starts a new import of the same address with Import again and opens it', async () => {
    const next = '33333333-0000-4000-8000-000000000002'
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(undone),
      [`POST ${imports}`]: () => Response.json(makeDetail({ id: next, state: 'Queued', draft: null, snapshot: null }), { status: 202 }),
      [`GET ${imports}/${next}`]: () => Response.json(makeDetail({ id: next, state: 'Queued', draft: null, snapshot: null })),
    })

    await pressAndWait(app.button('Import again'))

    expect(await posted(app, imports)[0]!.json()).toEqual({ url: 'https://recipes.example/pancakes' })
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${next}`))
  })

  it('offers Paste again for pasted text, with no address', async () => {
    const pasted = makeDetail({ state: 'RecipeDeleted', url: null, kind: 'Text', draft: null, snapshot: null, recipeDeletedAt: '2026-12-08T11:00:00Z' })
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(pasted) })

    expect(app.root.querySelector('[data-recipe-deleted]')).not.toBeNull()
    expect([...app.root.querySelectorAll('a')].some((a) => a.textContent?.includes('Paste again'))).toBe(true)
    expect(app.button('Import again')).toBeUndefined()
  })
})

describe('an import that cannot be opened', () => {
  it('says there is none at an address the server does not know', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => makeRefusalResponse(404, 'no-such-import', 'There is no import with that id in this household.'),
    })

    expect(app.root.querySelector('h1')!.textContent).toBe('Import not found')
  })

  it('says importing needs a connection when the server cannot be reached, and offers to try again', async () => {
    const app = await open(`/recipes/import/${importId}`)

    expect(app.root.querySelector('h1')!.textContent).toBe('Importing needs a connection')
    expect(app.button('Try again')).toBeTruthy()
  })
})

describe('a draft a model filled in', () => {
  const makeAiDraft = () =>
    makeDraft({
      method: 'PageText',
      aiFilled: { title: true, ingredients: true, steps: false },
      needsAiReview: true,
      ingredientGroups: [
        {
          name: null,
          lines: [
            makePageLine(),
            makePageLine({ text: '– 2 cups rice', quantity: { numerator: 2, denominator: 1 }, unit: 'cup', food: 'rice', note: null, suggestedByAi: true }),
          ],
        },
      ],
    })
  const openAiDraft = (extra: Answers = {}) =>
    open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ draft: makeAiDraft() })), ...extra })

  it('says at the top that AI filled in part of the recipe', async () => {
    const app = await openAiDraft()

    expect(app.root.querySelector('[data-import-source]')!.textContent).toContain('AI filled in part of this recipe.')
  })

  it('marks the title and the ingredients with words and an icon, and not the steps', async () => {
    const app = await openAiDraft()

    for (const part of ['title', 'ingredients']) {
      const mark = app.root.querySelector(`[data-ai-mark="${part}"]`)!
      expect(mark.textContent).toContain('Filled in by AI')
      expect(mark.querySelector('svg, [class*="i-lucide"], span.iconify')).not.toBeNull()
    }
    expect(app.root.querySelector('[data-ai-mark="steps"]')).toBeNull()
  })

  it('lists the line AI read as one to check, with its original text in view', async () => {
    const app = await openAiDraft()

    const marked = app.root.querySelectorAll('[data-line-to-check="ai"]')
    expect(marked).toHaveLength(1)
    expect(marked[0]!.querySelector('[data-original]')!.textContent).toContain('– 2 cups rice')
  })

  it('saves on the first press', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
    const app = await openAiDraft({
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })
    await openItemAt(app, 'ingredient', 2)
    app.type(app.input('Ingredient 2'), '– 3 cups rice')
    await app.settle()
    await pressAndWait(app.button('Save recipe'))

    const body = (await posted(app, recipes)[0]!.json()) as NewRecipe
    expect(body.importId).toBe(importId)
  })

  it('shows no notice or marks for a draft the page gave on its own', async () => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeDetail()) })

    expect(app.root.querySelector('[data-ai-mark], [data-line-to-check="ai"]')).toBeNull()
    expect(app.root.querySelector('[data-import-source]')!.textContent).not.toContain('AI')
  })
})

describe('a draft of a recipe the household already has', () => {
  const existing = '44444444-0000-4000-8000-000000000001'
  const sameSource = { recipeId: existing, title: 'Our pancakes', reason: 'SameSource' as const }
  const openWith = (duplicates: ImportDetail['duplicates'], extra: Answers = {}, over: Partial<ImportDetail> = {}) =>
    open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ duplicates, ...over })), ...extra })
  const notice = (app: App) => app.root.querySelector('[data-duplicate-notice]')

  it('shows no notice when the draft has no duplicates', async () => {
    const app = await openWith([])

    expect(notice(app)).toBeNull()
  })

  it('announces the duplicate when the draft appears', async () => {
    const app = await openWith([sameSource])

    expect(app.root.querySelector('[role="status"].sr-only')!.textContent).toContain('You already have this page: Our pancakes.')
  })

  it('shows the notice, saves anyway with the normal Save button and sends nothing extra for the duplicate', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
    const app = await openWith([sameSource], {
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })
    expect(notice(app)).not.toBeNull()

    await pressAndWait(app.button('Save recipe'))

    const body = (await posted(app, recipes)[0]!.json()) as NewRecipe
    expect(body.importId).toBe(importId)
    expect(Object.keys(body).sort()).toEqual(['importId', 'ingredientGroups', 'notes', 'stepGroups', 'title'].sort())
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes/new-recipe'))
  })

  it('opens the existing recipe from the link without saving anything', async () => {
    const app = await openWith([sameSource], { [`GET ${recipes}/${existing}`]: () => Response.json({ ...soup, id: existing }) })

    const link = [...notice(app)!.querySelectorAll('a')].find((a) => a.textContent === 'Our pancakes')!
    link.click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/${existing}`))
    expect(posted(app, recipes)).toHaveLength(0)
  })

  it('leads a link to a recipe that has since gone to the not found page', async () => {
    const app = await openWith([sameSource], {
      [`GET ${recipes}/${existing}`]: () => makeRefusalResponse(404, 'no-such-recipe', 'No such recipe.'),
    })

    await app.router.push(`/recipes/${existing}`)

    await vi.waitFor(() => expect(app.root.querySelector('h1')?.textContent).toBe('Recipe not found'))
  })

  it('puts what to do first: where it was read from, then the buttons, the duplicate and the unsplit notice', async () => {
    const app = await openWith([sameSource], {}, { draft: makeDraft({ unsplit: true }) })

    const inOrder = ['[data-import-source]', '[data-retry-with-ai]', '[data-duplicate-notice]', '[data-unsplit-notice]', '[name="title"]'].map(
      (selector) => app.root.querySelector(selector)!,
    )
    inOrder.slice(1).forEach((element, index) => expect(inOrder[index]!.compareDocumentPosition(element) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy())
  })
})

describe('the photo above the title', () => {
  const keptImage = { state: 'Kept', width: 1200, height: 800, version: 'abc123', failureReason: null } as const
  const fetchingImage = { state: 'Fetching', width: 0, height: 0, version: '', failureReason: null } as const
  const failedImage = { state: 'Failed', width: 0, height: 0, version: '', failureReason: 'The page\'s picture is too small.' } as const
  const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
  const photoPath = `${recipes}/new-recipe/photo`
  const refusePhoto = () => makeRefusalResponse(400, 'photo-invalid', 'That file is not a photo.')

  const buildSavingRoutes = (put = () => new Response(null, { status: 202 })): Answers => ({
    [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
    [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    [`PUT ${photoPath}`]: put,
    [`DELETE ${photoPath}`]: () => new Response(null, { status: 204 }),
  })
  const openWith = async (image: ImportDetail['image'], extra: Answers = buildSavingRoutes()) => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ draft: makeDraft({ imageUrl: 'https://cdn.example/pancakes.jpg' }), image })),
      ...extra,
    })
    if (image) await vi.waitFor(() => expect(findArea(app).getAttribute('data-photo-state')).toBe(image.state.toLowerCase()))
    return app
  }
  const findArea = (app: App) => app.root.querySelector<HTMLElement>('[data-import-photo]')!
  const listSent = (app: App) => app.requests.filter((r) => r.method !== 'GET').map((r) => `${r.method} ${new URL(r.url).pathname}`)
  const readSaved = async (app: App) => (await posted(app, recipes)[0]!.json()) as NewRecipe
  const chooseFile = async (app: App, name = 'mine.jpg') => {
    const input = findArea(app).querySelector<HTMLInputElement>('input[type="file"]')!
    Object.defineProperty(input, 'files', { value: [new File(['x'], name, { type: 'image/jpeg' })], configurable: true })
    input.dispatchEvent(new Event('change', { bubbles: true }))
    await app.settle()
  }
  const countChanges = (app: App) => app.root.querySelector('[data-editor-changes]')?.textContent ?? ''
  const readPickerLabel = (app: App) => findArea(app).querySelector('label')!.textContent!.trim()

  beforeAll(() => {
    URL.createObjectURL ??= () => 'blob:preview'
    URL.revokeObjectURL ??= () => {}
  })

  it('shows our copy of the page\'s photo above the title, to change or remove, and keeps it on save', async () => {
    const app = await openWith(keptImage)

    const img = findArea(app).querySelector('img')!
    expect(img.getAttribute('src')).toBe(`/api/households/${householdId}/imports/${importId}/image?v=abc123`)
    expect(img.getAttribute('alt')).toBe('The photo copied from the page')
    expect(findArea(app).compareDocumentPosition(app.input('Title')) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(readPickerLabel(app)).toBe('Change photo')
    expect(app.button('Remove photo')).toBeTruthy()
    expect(app.root.querySelector('[data-import-photo] [role="checkbox"]')).toBeNull()

    await pressAndWait(app.button('Save recipe'))

    expect((await readSaved(app)).keepPhoto).toBe(true)
    expect(listSent(app)).toEqual([`POST ${recipes}`])
  })

  it('shows a Paprika recipe\'s photo as the one from the file', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () =>
        Response.json(
          makeDetail({ kind: 'File', url: null, fileName: 'library.paprikarecipes', text: 'Soup', draft: makeDraft({ method: 'PaprikaFile', sourceUrl: null }), image: keptImage }),
        ),
    })

    await vi.waitFor(() => expect(findArea(app).querySelector('img')!.getAttribute('alt')).toBe('The photo from the file'))
  })

  it('never shows or fetches the address the page gave for its image', async () => {
    const app = await openWith(keptImage)

    expect(app.root.innerHTML).not.toContain('cdn.example/pancakes.jpg')
    expect([...app.root.querySelectorAll('img')].every((img) => img.getAttribute('src')!.startsWith('/api/'))).toBe(true)
    expect(app.requests.every((request) => !request.url.includes('cdn.example'))).toBe(true)
  })

  it('counts removing the photo as a change that Undo takes back, and saves a removed one with no photo request', async () => {
    const app = await openWith(keptImage)

    app.button('Remove photo').click()
    await app.settle()
    expect(countChanges(app)).toBe('1 change')
    expect(app.button('Keep the photo')).toBeTruthy()

    app.button('Undo').click()
    await app.settle()
    expect(countChanges(app)).toBe('')
    expect(app.button('Remove photo')).toBeTruthy()

    app.button('Remove photo').click()
    await app.settle()
    await pressAndWait(app.button('Save recipe'))

    expect((await readSaved(app)).keepPhoto).toBe(false)
    expect(listSent(app)).toEqual([`POST ${recipes}`])
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes/new-recipe'))
  })

  it('asks before leaving when only the photo changed', async () => {
    const app = await openWith(keptImage)
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)

    app.button('Remove photo').click()
    await app.settle()
    await app.router.push('/recipes')

    expect(confirm).toHaveBeenCalled()
  })

  it('makes the recipe and then sends it the photo the member chose instead', async () => {
    const app = await openWith(keptImage)

    await chooseFile(app)
    await pressAndWait(app.button('Save recipe'))

    expect(listSent(app)).toEqual([`POST ${recipes}`, `PUT ${photoPath}`])
    expect((await readSaved(app)).keepPhoto).toBe(true)
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes/new-recipe'))
  })

  it('keeps the one recipe when that photo is refused, says so and sends only the photo again', async () => {
    const app = await openWith(keptImage, buildSavingRoutes(refusePhoto))

    await chooseFile(app)
    await pressAndWait(app.button('Save recipe'))
    await expectToast('The recipe was saved, but the photo was not')
    await pressAndWait(app.button('Save recipe'))

    expect(listSent(app)).toEqual([`POST ${recipes}`, `PUT ${photoPath}`, `PUT ${photoPath}`])
    expect(app.where().fullPath).toBe(`/recipes/import/${importId}`)
  })

  it('deletes a photo removed after the recipe was made', async () => {
    const app = await openWith(keptImage, buildSavingRoutes(refusePhoto))
    await chooseFile(app)
    await pressAndWait(app.button('Save recipe'))

    app.button('Discard new photo').click()
    await app.settle()
    app.button('Remove photo').click()
    await app.settle()
    await pressAndWait(app.button('Save recipe'))

    expect(listSent(app)).toEqual([`POST ${recipes}`, `PUT ${photoPath}`, `DELETE ${photoPath}`])
  })

  it('says the photo is being looked for, and saves without it when it has not arrived', async () => {
    const app = await openWith(fetchingImage)

    expect(findArea(app).querySelector('[role="status"]')!.textContent).toContain("Looking for the page's photo…")
    expect(readPickerLabel(app)).toBe('Add a photo')
    expect(findArea(app).querySelector('img')).toBeNull()
    await pressAndWait(app.button('Save recipe'))

    expect((await readSaved(app)).keepPhoto).toBe(false)
    expect(listSent(app)).toEqual([`POST ${recipes}`])
  })

  const arriveLater = () => {
    const answer = { image: fetchingImage as ImportDetail['image'] }
    const routes = {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ image: answer.image })),
    }
    return { answer, routes }
  }

  it('shows the photo where it was looked for when it arrives', async () => {
    const { answer, routes } = arriveLater()
    const app = await openWith(fetchingImage, routes)

    answer.image = keptImage

    await vi.waitFor(() => expect(findArea(app).querySelector('img')).not.toBeNull(), { timeout: 4000 })
    expect(findArea(app).getAttribute('data-photo-state')).toBe('kept')
  })

  it('leaves the photo the member chose while waiting when the page\'s arrives', async () => {
    const { answer, routes } = arriveLater()
    const app = await openWith(fetchingImage, routes)
    await chooseFile(app)

    answer.image = keptImage

    await vi.waitFor(() => expect(findArea(app).getAttribute('data-photo-state')).toBe('kept'), { timeout: 4000 })
    expect(findArea(app).querySelector('[data-photo-preview]')).not.toBeNull()
    expect(countChanges(app)).toBe('1 change')
  })

  it('looks for the photo again after the recipe was refused, keeping what was typed', async () => {
    const { answer, routes } = arriveLater()
    const app = await openWith(fetchingImage, { ...routes, [`POST ${recipes}`]: () => makeRefusalResponse(400, 'recipe-invalid', 'This is not valid.') })
    app.type(app.input('Title'), 'Pancakes, my way')
    await pressAndWait(app.button('Save recipe'))

    answer.image = keptImage

    await vi.waitFor(() => expect(findArea(app).querySelector('img')).not.toBeNull(), { timeout: 4000 })
    expect(app.input('Title').value).toBe('Pancakes, my way')
  })

  it('stays in the editor after a refused photo, whatever the import says by then', async () => {
    const answer = { state: 'Drafted' as ImportDetail['state'] }
    const app = await openWith(fetchingImage, {
      ...buildSavingRoutes(refusePhoto),
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ state: answer.state, image: fetchingImage })),
    })
    await chooseFile(app)
    await pressAndWait(app.button('Save recipe'))

    answer.state = 'Saved'
    await new Promise((resolve) => setTimeout(resolve, 1800))

    expect(app.root.querySelector('h1')!.textContent).toBe('New recipe')
    expect(findArea(app).querySelector('[data-photo-preview]')).not.toBeNull()
    app.button('Discard new photo').click()
    await app.settle()
    expect(findArea(app).textContent).not.toContain('Looking for')
    expect(readPickerLabel(app)).toBe('Add a photo')
  })

  it.each([
    ['could not be copied', failedImage, false],
    ['was never there', undefined, undefined],
  ] as const)('offers to add a photo, with no empty box, when the page\'s %s', async (_, image, keepPhoto) => {
    const app = await openWith(image)

    expect(findArea(app).querySelector('[data-photo-picture]')).toBeNull()
    expect(findArea(app).textContent!.includes("The page's photo could not be copied.")).toBe(image !== undefined)
    expect(readPickerLabel(app)).toBe('Add a photo')
    await chooseFile(app)
    await pressAndWait(app.button('Save recipe'))

    expect((await readSaved(app)).keepPhoto).toBe(keepPhoto)
    expect(listSent(app)).toEqual([`POST ${recipes}`, `PUT ${photoPath}`])
  })

  it('sends nothing about a photo for an import with none', async () => {
    const app = await openWith(undefined)

    await pressAndWait(app.button('Save recipe'))

    expect('keepPhoto' in (await readSaved(app))).toBe(false)
    expect(listSent(app)).toEqual([`POST ${recipes}`])
  })
})

describe('the source of a draft', () => {
  const openDetail = (over: Partial<ImportDetail> = {}, width = 1280) =>
    open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeDetail(over)) }, width)
  const openPasted = (text: string, over: Partial<ImportDraftDetail> = {}) =>
    openDetail({ kind: 'Text', url: null, snapshot: null, text, draft: makeUnstructuredDraft({ method: 'PastedText', sourceUrl: null, ...over }) })
  const findPanel = (root: ParentNode) => root.querySelector<HTMLElement>('[data-source-panel]')
  const listMarks = (root: ParentNode) => [...root.querySelectorAll('[data-source-panel] mark')].map((mark) => mark.textContent)
  const doubtful = makePageLine({ text: 'juice of ½ lemon', quantity: null, unit: null, food: 'juice of ½ lemon', note: null, doubtful: true })

  it('lists every ingredient as written under its headings and highlights a line until it is checked', async () => {
    const app = await openDetail({
      draft: makeDraft({
        ingredientGroups: [
          { name: 'Batter', lines: [makePageLine()] },
          { name: 'To serve', lines: [doubtful] },
        ],
      }),
    })

    const written = app.root.querySelector('[data-source-written]')!
    expect([...written.querySelectorAll('h3, h4, li')].map((e) => e.textContent!.trim())).toEqual([
      'Ingredients, as written',
      'Batter',
      '1 1/2 cups flour, sifted',
      'To serve',
      'juice of ½ lemon (to check)',
    ])
    expect(listMarks(app.root)).toEqual(['juice of ½ lemon'])

    app.root.querySelector<HTMLButtonElement>('button[aria-label="Looks right: juice of ½ lemon"]')!.click()
    await app.settle()
    expect(listMarks(app.root)).toEqual([])

    app.button('Undo').click()
    await app.settle()
    expect(listMarks(app.root)).toEqual(['juice of ½ lemon'])
  })

  it('highlights the line in pasted text, leaving the text as it was and its markup as text', async () => {
    const pasted = 'Stew <b>night</b>\n\nIngredients\njuice of ½ lemon'
    const app = await openPasted(pasted, { ingredientGroups: [{ name: null, lines: [doubtful] }] })

    const region = app.root.querySelector('[aria-label="The text you pasted"]')!
    expect(region.textContent).toBe(pasted)
    expect(region.querySelector('b')).toBeNull()
    expect(listMarks(app.root)).toEqual(['juice of ½ lemon'])
    expect(findPanel(app.root)!.querySelector('h2')!.textContent).toBe('The pasted text')
  })

  it('stands beside the recipe on a wide screen until closed, and comes back', async () => {
    const app = await openDetail()
    expect(app.button('Show the page')).toBeUndefined()

    app.button('Close').click()
    await app.settle()
    expect(findPanel(app.root)).toBeNull()
    expect(document.activeElement).toBe(app.button('Show the page'))

    app.button('Show the page').click()
    await app.settle()
    expect(app.button('Show the page')).toBeUndefined()
    expect(document.activeElement).toBe(findPanel(app.root)!.querySelector('h2'))
  })

  const findSheet = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  const showSheet = async (app: App, label = 'Show the page') => {
    app.button(label).focus()
    app.button(label).click()
    await vi.waitFor(() => expect(findSheet()).not.toBeNull())
  }

  it('is not on the page of a narrower screen until asked for, and closing it keeps what was typed', async () => {
    const app = await openDetail({}, 1024)
    expect(findPanel(document.body)).toBeNull()
    app.type(app.input('Title'), 'Pancakes, my way')

    await showSheet(app)

    expect(findSheet()!.textContent).toContain('Open the page')
    expect([...findSheet()!.querySelectorAll('h2')].filter((h) => h.textContent!.trim() === 'The page')).toHaveLength(1)
    findSheet()!.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click()
    await vi.waitFor(() => expect(findSheet()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(app.button('Show the page')))
    expect(app.input('Title').value).toBe('Pancakes, my way')
  })

  it('moves into the column, closed before or not, when the window grows while the sheet is open, without starting the recipe again', async () => {
    const app = await openDetail({}, 1024)
    const title = app.input('Title')
    app.type(title, 'Pancakes, my way')
    viewport.resize(1280)
    await app.settle()
    findPanel(app.root)!.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click()
    viewport.resize(1024)
    await app.settle()
    await showSheet(app)

    viewport.resize(1280)

    await vi.waitFor(() => expect(findSheet()).toBeNull())
    expect(app.input('Title')).toBe(title)
    expect(title.value).toBe('Pancakes, my way')
    await vi.waitFor(() => expect(document.activeElement).toBe(findPanel(app.root)!.querySelector('h2')))
  })

  it('moves focus to the button when the window narrows from inside the column, and not from the recipe', async () => {
    const app = await openDetail()
    app.input('Title').focus()

    viewport.resize(1024)
    await app.settle()
    expect(document.activeElement).toBe(app.input('Title'))

    viewport.resize(1280)
    await app.settle()
    expect(document.activeElement).toBe(app.input('Title'))
    findPanel(app.root)!.querySelector<HTMLAnchorElement>('[data-source-link]')!.focus()
    viewport.resize(1024)

    await vi.waitFor(() => expect(document.activeElement).toBe(app.button('Show the page')))
  })

  it("moves focus from the button to the column's heading when the column takes its place", async () => {
    const app = await openDetail({}, 1024)
    app.button('Show the page').focus()

    viewport.resize(1280)

    await vi.waitFor(() => expect(document.activeElement).toBe(findPanel(app.root)!.querySelector('h2')))
  })

  it.each([
    ['The pasted text', 'Show the text', { kind: 'Text', url: null, snapshot: null, text: 'Stew' }, 'PastedText'],
    ["The file's text", 'Show the text', { kind: 'File', url: null, snapshot: null, text: 'Stew', fileName: 'stew.pdf' }, 'DocumentText'],
    ['The file', 'Show the file', { kind: 'File', url: null, snapshot: null, text: null, fileName: 'card.jpg' }, 'ImageRead'],
    ['Your photo', 'Show the photo', { kind: 'File', url: null, snapshot: null, text: null, fileName: 'card.jpg', sourcePictures: 1 }, 'ImageRead'],
    ['Your photos', 'Show the photos', { kind: 'File', url: null, snapshot: null, text: null, fileName: 'card.docx', sourcePictures: 2 }, 'ImageRead'],
  ] as const)('calls the source "%s" behind "%s"', async (name, label, over, method) => {
    const app = await openDetail({ ...over, draft: makeUnstructuredDraft({ method }) }, 390)

    await showSheet(app, label)

    expect(findSheet()!.querySelector('h2')!.textContent!.trim()).toBe(name)
  })
})

describe('the yield, times and notes of a draft', () => {
  const openImportWithFacts = () =>
    open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () =>
        Response.json(
          makeDetail({
            draft: makeDraft({
              yield: 'Serves 4 to 6',
              parsedYield: { amount: { numerator: 4, denominator: 1 }, amountTo: { numerator: 6, denominator: 1 }, unit: 'servings' },
              prepMinutes: 10,
              cookMinutes: 45,
            }),
          }),
        ),
    })

  it('prefills the review editor with the yield, times and notes', async () => {
    const app = await openImportWithFacts()

    expect(app.input('Makes').value).toBe('4 to 6 servings')
    expect(app.input('Prep').value).toBe('10 min')
    expect(app.input('Cook').value).toBe('45 min')
    expect(app.input('Total').value).toBe('')
    expect(app.root.querySelector('[data-note] [data-row]')!.textContent).toBe('Keeps two days.')
  })

  it('no longer says they are not saved', async () => {
    const app = await openImportWithFacts()

    expect(app.root.textContent).not.toContain('not saved with the recipe yet')
    expect(app.root.querySelector('[data-source-left-out]')).toBeNull()
  })

  it('sends them when the recipe is saved', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ draft: makeDraft({ parsedYield: { amount: { numerator: 4, denominator: 1 }, amountTo: null, unit: 'servings' }, prepMinutes: 10 }) })),
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })
    await pressAndWait(app.button('Save recipe'))

    const body = (await posted(app, recipes)[0]!.json()) as NewRecipe
    expect(body).toMatchObject({ yield: { amount: { numerator: 4, denominator: 1 }, unit: 'servings' }, prepMinutes: 10, notes: ['Keeps two days.'] })
  })
})

describe('the photo a draft was read from', () => {
  const pictureAddress = (index: number) => `/api/households/${householdId}/imports/${importId}/source-pictures/${index}`
  const openPhoto = (sourcePictures: number, width = 1280, extra: Answers = {}) =>
    open(
      `/recipes/import/${importId}`,
      {
        [`GET ${imports}/${importId}`]: () =>
          Response.json(
            makeDetail({
              kind: 'File',
              url: null,
              snapshot: null,
              text: null,
              fileName: 'card.jpg',
              sourcePictures,
              draft: makeUnstructuredDraft({ method: 'ImageRead', needsAiReview: true, aiFilled: { title: true, ingredients: true, steps: true } }),
            }),
          ),
        ...extra,
      },
      width,
    )
  const findSheet = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  const findPanel = (app: App) => app.root.querySelector<HTMLElement>('[data-source-panel]')!
  const listImages = (within: ParentNode) => [...within.querySelectorAll<HTMLImageElement>('img')]
  const findZoom = (within: ParentNode, name: 'Zoom in' | 'Zoom out') => within.querySelector<HTMLButtonElement>(`button[aria-label="${name}"]`)!
  const readZoom = (image: HTMLImageElement) => image.style.getPropertyValue('--kf-zoom')
  const finish = async (app: App, image: HTMLImageElement, event: 'load' | 'error' = 'load') => {
    image.dispatchEvent(new Event(event))
    await app.settle()
  }

  it('stands beside the recipe from our own API, and the page says it was read from the photo', async () => {
    const app = await openPhoto(1)
    const panel = findPanel(app)

    expect(panel.querySelector('h2')!.textContent).toBe('Your photo')
    await vi.waitFor(() => expect(listImages(panel).map((image) => image.getAttribute('src'))).toEqual([pictureAddress(0)]))
    expect(panel.textContent).toContain('Opening the photo…')
    await finish(app, listImages(panel)[0]!)
    expect(panel.textContent).not.toContain('Opening the photo…')
    expect(panel.querySelector('[role="region"]')!.getAttribute('aria-label')).toBe('Your photo')
    expect(panel.querySelector('[role="region"]')!.getAttribute('tabindex')).toBe('0')
    expect(panel.querySelector('[data-source-file]')!.textContent).toBe('card.jpg')
    expect(app.root.querySelector('[data-import-source]')!.textContent).toContain('Read from your photo by AI.')
    expect(app.root.querySelector('[role="status"]')!.textContent).toContain('Check it against your photo, then save it.')
  })

  it('says what was not found in the photo', async () => {
    const app = await openPhoto(1, 1280, {
      [`GET ${imports}/${importId}`]: () =>
        Response.json(makeDetail({ kind: 'File', url: null, fileName: 'card.jpg', sourcePictures: 1, draft: makeUnstructuredDraft({ method: 'ImageRead' }) })),
    })

    expect(findPanel(app).querySelector('[data-source-gaps] h3')!.textContent).toBe('Not found in the photo')
  })

  it.each([1024, 390])('opens in a panel at %i px, and closing it returns focus to the button', async (width) => {
    const app = await openPhoto(1, width)
    expect(listImages(document.body)).toEqual([])

    app.button('Show the photo').focus()
    app.button('Show the photo').click()

    await vi.waitFor(() => expect(findSheet()?.querySelector('img')?.getAttribute('src')).toBe(pictureAddress(0)))
    findSheet()!.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click()
    await vi.waitFor(() => expect(findSheet()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(app.button('Show the photo')))
  })

  it.each(['load', 'error'] as const)('asks for the second picture only once the first has ended with %s', async (event) => {
    const app = await openPhoto(2)
    const panel = findPanel(app)

    expect(panel.querySelector('h2')!.textContent).toBe('Your photos')
    expect(app.root.querySelector('[data-import-source]')!.textContent).toContain('Read from your photos by AI.')
    await vi.waitFor(() => expect(listImages(panel).map((image) => image.getAttribute('src'))).toEqual([pictureAddress(0)]))
    await finish(app, listImages(panel)[0]!, event)

    expect(listImages(panel).at(-1)!.getAttribute('src')).toBe(pictureAddress(1))
    await finish(app, listImages(panel).at(-1)!)
    expect([...panel.querySelectorAll('[role="region"]')].at(-1)!.getAttribute('aria-label')).toBe('Photo 2 of 2')
  })

  it('zooms to four times as wide and back, each button off at its end', async () => {
    const app = await openPhoto(1)
    const panel = findPanel(app)
    await vi.waitFor(() => expect(listImages(panel)).toHaveLength(1))
    const image = listImages(panel)[0]!
    await finish(app, image)
    const press = async (name: 'Zoom in' | 'Zoom out') => {
      findZoom(panel, name).focus()
      findZoom(panel, name).click()
      await app.settle()
    }

    expect(findZoom(panel, 'Zoom out').disabled).toBe(true)
    await press('Zoom in')
    await press('Zoom in')
    expect(readZoom(image)).toBe('4')
    expect(findZoom(panel, 'Zoom in').disabled).toBe(true)
    expect(document.activeElement).toBe(findZoom(panel, 'Zoom out'))

    await press('Zoom out')
    await press('Zoom out')
    expect(readZoom(image)).toBe('1')
    expect(findZoom(panel, 'Zoom out').disabled).toBe(true)
    expect(document.activeElement).toBe(findZoom(panel, 'Zoom in'))
  })

  it('zooms in on a press of the picture, and at the largest goes back to the whole of it', async () => {
    const app = await openPhoto(1)
    const panel = findPanel(app)
    await vi.waitFor(() => expect(listImages(panel)).toHaveLength(1))
    const image = listImages(panel)[0]!
    await finish(app, image)

    const zooms: string[] = []
    for (let times = 0; times < 3; times++) {
      image.click()
      await app.settle()
      zooms.push(readZoom(image))
    }

    expect(zooms).toEqual(['2', '4', '1'])
  })

  it('scrolls the frame so that the middle stays in the middle for a button, and the pressed spot under the pointer', async () => {
    const app = await openPhoto(1)
    const panel = findPanel(app)
    await vi.waitFor(() => expect(listImages(panel)).toHaveLength(1))
    const image = listImages(panel)[0]!
    await finish(app, image)
    const frame = panel.querySelector<HTMLElement>('[role="region"]')!
    Object.defineProperties(frame, { clientWidth: { value: 300 }, clientHeight: { value: 400 } })
    // At 1 a scrollbar takes 60 px, so the first step makes the picture 2.5 times as wide.
    const measure = () => ({ 1: 240, 2: 600, 4: 1200 })[readZoom(image)]
    Object.defineProperties(image, { offsetWidth: { get: measure }, offsetHeight: { get: measure } })
    vi.spyOn(frame, 'getBoundingClientRect').mockReturnValue(new DOMRect(900, 200, 300, 400))

    findZoom(panel, 'Zoom in').click()
    await app.settle()
    expect([frame.scrollLeft, frame.scrollTop]).toEqual([225, 100])

    image.dispatchEvent(new MouseEvent('click', { bubbles: true, clientX: 1000, clientY: 250 }))
    await app.settle()
    expect([frame.scrollLeft, frame.scrollTop]).toEqual([550, 250])
  })

  it('does nothing when a picture arrives after its panel was closed', async () => {
    const app = await openPhoto(1, 390)
    app.button('Show the photo').click()
    await vi.waitFor(() => expect(findSheet()?.querySelector('img')).toBeTruthy())
    const image = findSheet()!.querySelector('img')!
    findSheet()!.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click()
    await vi.waitFor(() => expect(findSheet()).toBeNull())
    const problems: unknown[] = []
    const note = (event: ErrorEvent) => {
      event.preventDefault()
      problems.push(event.error)
    }
    window.addEventListener('error', note)

    image.dispatchEvent(new Event('load'))

    window.removeEventListener('error', note)
    expect(problems).toEqual([])
  })

  it('says a photo could not be shown when the household cannot be found, and looks again on request', async () => {
    const app = await openPhoto(1, 390)
    vi.spyOn(useHouseholdStore(), 'resolve').mockRejectedValueOnce(new Error('offline'))
    app.button('Show the photo').click()

    await vi.waitFor(() => expect(findSheet()?.textContent).toContain('The photo could not be shown.'))
    expect(findSheet()!.querySelector('img')).toBeNull()
    ;[...findSheet()!.querySelectorAll('button')].find((button) => button.textContent!.trim() === 'Try again')!.click()

    await vi.waitFor(() => expect(findSheet()!.querySelector('img')?.getAttribute('src')).toBe(pictureAddress(0)))
  })

  it('names the group of each of several pictures, so their buttons can be told apart', async () => {
    const app = await openPhoto(2)

    expect([...findPanel(app).querySelectorAll('[role="group"]')].map((group) => group.getAttribute('aria-label'))).toEqual(['Photo 1 of 2', 'Photo 2 of 2'])
  })

  it('says a picture could not be shown, asks for it again on request, and leaves the recipe to be saved', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
    const app = await openPhoto(1, 1280, {
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })
    const panel = findPanel(app)
    await vi.waitFor(() => expect(listImages(panel)).toHaveLength(1))
    const first = listImages(panel)[0]!
    await finish(app, first, 'error')

    expect(panel.textContent).toContain('The photo could not be shown.')
    expect(listImages(panel)).toEqual([])
    app.button('Try again').focus()
    app.button('Try again').click()
    await app.settle()

    expect(document.activeElement).toBe(panel.querySelector('[role="group"]'))
    expect(listImages(panel)).toHaveLength(1)
    expect(listImages(panel)[0]).not.toBe(first)
    expect(listImages(panel)[0]!.getAttribute('src')).toBe(pictureAddress(0))
    expect(panel.textContent).toContain('Opening the photo…')
    app.type(app.input('Title'), 'Pancakes, my way')
    await pressAndWait(app.button('Save recipe'))
    expect(((await posted(app, recipes)[0]!.json()) as NewRecipe).title).toBe('Pancakes, my way')
  })

  it('asks for no picture of a scanned PDF', async () => {
    const app = await openPhoto(0)

    expect(findPanel(app).querySelector('h2')!.textContent).toBe('The file')
    expect(listImages(app.root)).toEqual([])
  })
})
