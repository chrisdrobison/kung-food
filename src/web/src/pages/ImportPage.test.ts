import 'fake-indexeddb/auto'
import { File as NodeFile } from 'node:buffer'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ImportDetail, ImportDraftDetail, ImportFailureCode, ImportDraftLineDetail, NewRecipe } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pressAndWait } from '@/test/pressAndWait'
import { household, householdId, soup } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'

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

async function open(path: string, answers: Answers = {}) {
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
})

describe('starting an import', () => {
  it('posts the address and goes to the import by its id', async () => {
    const app = await open('/recipes/import', {
      [`POST ${imports}`]: () => Response.json(makeDetail({ state: 'Queued', draft: null, snapshot: null }), { status: 202 }),
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ state: 'Queued', draft: null, snapshot: null })),
    })

    app.type(app.input('Recipe web address'), ' https://recipes.example/pancakes ')
    await pressAndWait(app.button('Import recipe'))

    expect(await posted(app, imports)[0]!.json()).toEqual({ url: 'https://recipes.example/pancakes' })
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${importId}`))
  })

  it('shows an address the server refuses on the field and moves focus there', async () => {
    const app = await open('/recipes/import', {
      [`POST ${imports}`]: () => makeRefusalResponse(400, 'import-url-invalid', 'Give the full address of a web page, starting with http:// or https://.'),
    })

    app.type(app.input('Recipe web address'), 'not an address')
    await pressAndWait(app.button('Import recipe'))

    const field = app.input('Recipe web address')
    expect(field.getAttribute('aria-invalid')).toBe('true')
    expect(document.activeElement).toBe(field)
    expect(text(app)).toContain('Give the full address of a web page')
    expect(app.where().fullPath).toBe('/recipes/import')
  })

  it('asks for an address when the field is empty and sends nothing', async () => {
    const app = await open('/recipes/import')

    await pressAndWait(app.button('Import recipe'))

    expect(text(app)).toContain('Paste the address of a recipe page.')
    expect(app.requests.some((r) => r.method === 'POST')).toBe(false)
  })

  it('says importing needs a connection when the server cannot be reached', async () => {
    const app = await open('/recipes/import')

    app.type(app.input('Recipe web address'), 'https://recipes.example/pancakes')
    await pressAndWait(app.button('Import recipe'))

    expect(text(app)).toContain('Importing needs a connection')
    expect(app.where().fullPath).toBe('/recipes/import')
  })
})

describe('starting an import of a file', () => {
  const makePdf = (name = 'stew.pdf', size = 1000) => {
    const made = new NodeFile(['%PDF'], name, { type: 'application/pdf' }) as unknown as File
    Object.defineProperty(made, 'size', { value: size })
    return made
  }
  const choose = (app: App, chosen: File) => {
    const input = app.input('Recipe file')
    Object.defineProperty(input, 'files', { value: [chosen], configurable: true })
    input.dispatchEvent(new Event('change', { bubbles: true }))
  }
  const queued = () => Response.json(makeDetail({ state: 'Queued', kind: 'File', url: null, fileName: 'stew.pdf', draft: null, snapshot: null }), { status: 202 })
  const files = `${imports}/files`

  it('offers File beside the other two choices and preselects it with ?source=file', async () => {
    const app = await open('/recipes/import?source=file')

    const labels = [...app.root.querySelectorAll('[role="radio"]')].map((r) => r.closest('label')?.textContent?.trim())
    expect(labels).toEqual(['Web address', 'Pasted text', 'File'])
    expect(app.input('Recipe file').getAttribute('accept')).toBe('.pdf,.docx,.jpg,.jpeg,.png,.heic,.heif,.paprikarecipes,.paprikarecipe')
    expect(text(app)).toContain('A scan or photo is sent to an AI model.')
    expect(text(app)).not.toContain('Nothing is saved until you have reviewed it.')
    app.root.querySelector<HTMLElement>('[data-import-about]')!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')).not.toBeNull())
    const about = document.body.querySelector('[data-info-content]')!.textContent!
    expect(about).toContain('Nothing is saved until you have reviewed it.')
    expect(about).toContain('exported from the Paprika app (.paprikarecipes), up to 50 MB')
    expect(document.body.querySelectorAll('[data-import-review-first]')).toHaveLength(1)
    expect(app.root.querySelectorAll('button[class~="bg-primary"]')).toHaveLength(1)
    expect(app.button('Import file')).toBeTruthy()
    expect(app.button('Import recipe')).toBeUndefined()
  })

  it('switches to the file field when File is chosen', async () => {
    const app = await open('/recipes/import')

    ;[...app.root.querySelectorAll<HTMLElement>('[role="radio"]')].find((r) => r.closest('label')?.textContent?.trim() === 'File')!.click()
    await app.settle()

    expect(app.input('Recipe file').type).toBe('file')
    expect(app.button('Import file')).toBeTruthy()
  })

  it('posts the file as multipart and goes to the import by its id', async () => {
    const app = await open('/recipes/import?source=file', {
      [`POST ${files}`]: queued,
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ state: 'Queued', kind: 'File', url: null, draft: null, snapshot: null })),
    })

    choose(app, makePdf())
    await pressAndWait(app.button('Import file'))

    const request = posted(app, files)[0]!
    expect(request.headers.get('content-type')).toContain('multipart/form-data')
    expect(await request.text()).toContain('name="file"')
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${importId}`))
  })

  it.each([
    ['no file', undefined, 'Choose a PDF, a Word .docx file, a photo or a Paprika .paprikarecipes file.'],
    ['a file of another type', makePdf('stew.doc'), 'Choose a PDF, a Word .docx file, a photo or a Paprika .paprikarecipes file. Save an old .doc file as .docx or PDF first.'],
    ['an empty file', makePdf('stew.pdf', 0), 'This file is empty. Choose a different one.'],
    ['a file over 10 MB', makePdf('stew.pdf', 10 * 1024 * 1024 + 1), 'This file is larger than 10 MB. Choose a smaller one.'],
  ])('refuses %s on the field, moves focus there and sends nothing', async (_name, chosen, message) => {
    const app = await open('/recipes/import?source=file')

    if (chosen) choose(app, chosen)
    await pressAndWait(app.button('Import file'))

    expect(text(app)).toContain(message)
    expect(app.input('Recipe file').getAttribute('aria-invalid')).toBe('true')
    expect(document.activeElement).toBe(app.input('Recipe file'))
    expect(app.requests.some((r) => r.method === 'POST')).toBe(false)
  })

  it('drops the refusal once another file is chosen', async () => {
    const app = await open('/recipes/import?source=file')
    choose(app, makePdf('stew.pdf', 10 * 1024 * 1024 + 1))
    await pressAndWait(app.button('Import file'))

    choose(app, makePdf())
    await app.settle()

    expect(text(app)).not.toContain('This file is larger than 10 MB.')
    expect(app.input('Recipe file').getAttribute('aria-invalid')).toBeNull()
  })

  it('shows what the server says about a file it refuses on the field', async () => {
    const app = await open('/recipes/import?source=file', {
      [`POST ${files}`]: () => makeRefusalResponse(413, 'import-file-too-large', 'The file is larger than 10 MB.'),
    })

    choose(app, makePdf())
    await pressAndWait(app.button('Import file'))

    expect(text(app)).toContain('The file is larger than 10 MB.')
    expect(document.activeElement).toBe(app.input('Recipe file'))
  })

  it('says importing needs a connection when the server cannot be reached', async () => {
    const app = await open('/recipes/import?source=file')

    choose(app, makePdf())
    await pressAndWait(app.button('Import file'))

    await expectToast('Importing needs a connection. Try again when you are back online.')
    expect(app.where().fullPath).toBe('/recipes/import?source=file')
  })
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
    const app = await openImportView({ draft: makeDraft({ method: 'DocumentText', sourceUrl: null }) })

    const panel = app.root.querySelector('[data-source-panel]')!
    expect(panel.querySelector('h2')!.textContent).toBe("The file's text")
    expect(panel.querySelector('[data-source-file]')!.textContent).toBe('stew.pdf')
    expect(panel.querySelector('[data-source-method]')).toBeNull()
    const region = panel.querySelector('[data-pasted-text]')!
    expect(region.getAttribute('aria-label')).toBe('The text taken from the file')
    expect(region.getAttribute('tabindex')).toBe('0')
    expect(region.textContent).toContain('1 cup flour')
    expect(panel.textContent).toContain('No steps were found in the text.')
    expect(app.root.querySelector('[role="status"]')!.textContent).toContain("beside the file's text")
  })

  it('shows a Paprika draft with its tags and the recipe beside it', async () => {
    const app = await openImportView({
      fileName: 'library.paprikarecipes',
      text: 'Lentil Soup\n\nIngredients\n2 cups red lentils',
      draft: makeDraft({ method: 'PaprikaFile', sourceUrl: null, suggestedTags: ['Soups', 'Weeknight'] }),
    })

    const panel = app.root.querySelector('[data-source-panel]')!
    expect(panel.querySelector('[data-source-file]')!.textContent).toBe('library.paprikarecipes')
    expect(panel.querySelector('[data-source-method]')).toBeNull()
    expect(panel.querySelector('[data-pasted-text]')!.textContent).toContain('2 cups red lentils')
    expect([...app.root.querySelectorAll('[data-tag-chip] > span')].map((chip) => chip.textContent?.trim())).toEqual(['Soups', 'Weeknight'])
    expect(app.root.querySelector('[data-import-source]')!.textContent).not.toContain('AI')
  })

  it('shows a draft read from a photo with the file name, no text pane, and the AI notice', async () => {
    const app = await openImportView({
      fileName: 'card.jpg',
      text: null,
      draft: makeDraft({ method: 'ImageRead', sourceUrl: null, aiFilled: { title: true, ingredients: true, steps: true }, needsAiReview: true }),
    })

    const panel = app.root.querySelector('[data-source-panel]')!
    expect(panel.querySelector('h2')!.textContent).toBe('The file')
    expect(panel.querySelector('[data-source-file]')!.textContent).toBe('card.jpg')
    expect(panel.querySelector('[data-source-method]')).toBeNull()
    expect(panel.querySelector('[data-pasted-text]')).toBeNull()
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
    const app = await openImportView({ fileName: '<img src=x>.pdf', draft: makeDraft({ method: 'DocumentText', sourceUrl: null }) })

    expect(app.root.querySelector('[data-source-file]')!.textContent).toBe('<img src=x>.pdf')
    expect(app.root.querySelector('[data-source-panel] img')).toBeNull()
  })

  it('says in the unsplit notice, for a file too, that all the text is in the first step', async () => {
    const app = await openImportView({ draft: makeDraft({ method: 'DocumentText', sourceUrl: null, unsplit: true }) })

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

  it('shows the draft in the editor with the page beside it: a link that opens in a new tab, the method, the author, the notes and what is missing', async () => {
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
    expect(link.textContent).toContain('Buttermilk Pancakes')
    const panel = app.root.querySelector('[data-source-panel]')!.textContent!
    expect(panel).not.toContain('JSON-LD')
    expect(panel).toContain('Author: Jane Cook')
    expect(panel).toContain('Keeps two days.')
    expect(panel).toContain('No steps were found on the page.')
    expect(app.root.querySelector('iframe')).toBeNull()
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
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ draft: makeDraft({ method: 'ImageRead' }) })),
    })

    expect(app.button('Retry with AI')).toBeUndefined()
  })

  it('gives the review editor no photo picker of its own', async () => {
    const app = await openDraft()

    expect(app.root.querySelector('[data-recipe-photo]')).toBeNull()
    expect(app.root.querySelector('input[type="file"][name="photo"]')).toBeNull()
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

describe('the import from your browser section of the start page', () => {
  const stubPointer = (fine: boolean) =>
    vi.stubGlobal('matchMedia', (query: string) => ({
      matches: fine && query.includes('any-pointer: fine'),
      media: query,
      addEventListener() {},
      removeEventListener() {},
    }))
  const section = (app: App) => app.root.querySelector<HTMLElement>('section#bookmark')!

  afterEach(() => vi.unstubAllGlobals())

  it('comes below the import queue, with a heading and what it is for in a popover', async () => {
    const app = await open('/recipes/import')

    const queue = app.root.querySelector('[data-import-queue]') ?? app.root.querySelector('form')!
    expect(queue.compareDocumentPosition(section(app)) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(section(app).querySelector('h2')!.textContent).toBe('Import from your browser')
    section(app).querySelector<HTMLElement>('[data-bookmark-about]')!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')).not.toBeNull())
    const about = document.body.querySelector('[data-info-content]')!.textContent!
    expect(about).toContain('For recipe sites that block Kung Food or that you have to sign in to.')
    expect(about).toContain('Nothing is sent until you press Import recipe there.')
  })

  it('with a mouse offers a draggable link that does nothing when clicked, and a button to copy the code', async () => {
    stubPointer(true)
    const app = await open('/recipes/import')

    expect(section(app).textContent).toContain('Drag this to your bookmarks bar, then press it on any recipe page.')
    const link = section(app).querySelector<HTMLAnchorElement>('a[data-bookmark-link]')!
    expect(link.textContent!.trim()).toBe('Import to Kung Food')
    expect(link.getAttribute('href')).toMatch(/^javascript:/)
    expect(decodeURIComponent(link.getAttribute('href')!)).toContain(window.location.origin)
    expect(decodeURIComponent(link.getAttribute('href')!)).toContain('/recipes/import/from-browser')
    expect(link.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }))).toBe(false)
    expect(section(app).querySelector('[data-bookmark-copy]')!.textContent).toContain('Copy the code')
  })

  it('with a finger only offers the code to copy and no link', async () => {
    stubPointer(false)
    const app = await open('/recipes/import')

    expect(section(app).textContent).toContain('Copy this code, save it as the address of a bookmark, then press that on any recipe page.')
    expect(section(app).textContent).not.toContain('Drag this')
    expect(section(app).querySelector('a[data-bookmark-link]')).toBeNull()
    expect(section(app).querySelector('[data-bookmark-copy]')).not.toBeNull()
  })

  it('copies the same address the link has and says so in a toast', async () => {
    stubPointer(true)
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, clipboard: { writeText } })
    const app = await open('/recipes/import')

    section(app).querySelector<HTMLElement>('[data-bookmark-copy]')!.click()
    await app.settle()

    expect(writeText).toHaveBeenCalledWith(section(app).querySelector('a[data-bookmark-link]')!.getAttribute('href'))
    await vi.waitFor(() => expect(readToasts()).toEqual(['Copied.']))
  })

  it('shows the code selected in a field when the clipboard refuses', async () => {
    vi.stubGlobal('navigator', { ...navigator, clipboard: { writeText: vi.fn().mockRejectedValue(new Error('no')) } })
    const app = await open('/recipes/import')

    section(app).querySelector<HTMLElement>('[data-bookmark-copy]')!.click()
    await app.settle()

    const field = section(app).querySelector<HTMLInputElement>('[data-bookmark-code]')!
    expect(field.readOnly).toBe(true)
    expect(field.value).toMatch(/^javascript:/)
    expect(section(app).querySelector('[data-bookmark-not-copied]')!.textContent).toContain('It is selected')
  })

  it('scrolls to the section when the address ends in #bookmark', async () => {
    const scroll = vi.spyOn(Element.prototype, 'scrollIntoView')
    await open('/recipes/import#bookmark')
    await vi.waitFor(() => expect(scroll).toHaveBeenCalled())
    expect(scroll.mock.contexts[0]).toBe(document.getElementById('bookmark'))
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
  const similar = { recipeId: '44444444-0000-4000-8000-000000000002', title: 'Fluffy pancakes', reason: 'SimilarContent' as const }
  const openWith = (duplicates: ImportDetail['duplicates'], extra: Answers = {}, over: Partial<ImportDetail> = {}) =>
    open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeDetail({ duplicates, ...over })), ...extra })
  const notice = (app: App) => app.root.querySelector('[data-duplicate-notice]')

  it('tells the member plainly when the same page is already in the library and lists the recipe as a link', async () => {
    const app = await openWith([sameSource])

    expect(notice(app)!.textContent).toContain('You already have this recipe from the same page')
    expect(notice(app)!.textContent).toContain('saved from the same page')
    const link = [...notice(app)!.querySelectorAll('a')].find((a) => a.textContent === 'Our pancakes')!
    expect(link.getAttribute('href')).toBe(`/recipes/${existing}`)
  })

  it('says a recipe only looks like one they have when no listed recipe came from the same page', async () => {
    const app = await openWith([similar])

    expect(notice(app)!.textContent).toContain('This looks like a recipe you already have')
    expect(notice(app)!.textContent).toContain('a similar title')
  })

  it('shows no notice when the draft has no duplicates', async () => {
    const app = await openWith([])

    expect(notice(app)).toBeNull()
  })

  it('announces the duplicate when the draft appears', async () => {
    const app = await openWith([sameSource])

    expect(app.root.querySelector('[role="status"].sr-only')!.textContent).toContain('You already have this recipe from the same page')
  })

  it('saves anyway with the normal Save button and sends nothing extra for the duplicate', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
    const app = await openWith([sameSource], {
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })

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

  it('shows the duplicate notice before the AI notice when both apply', async () => {
    const app = await openWith(
      [sameSource],
      {},
      { draft: makeDraft({ method: 'PageText', aiFilled: { title: true, ingredients: false, steps: false }, needsAiReview: true }) },
    )

    const order = notice(app)!.compareDocumentPosition(app.root.querySelector('[data-import-source]')!)
    expect(order & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })
})

describe('the photo copied from the page', () => {
  const keptImage = { state: 'Kept', width: 1200, height: 800, version: 'abc123', failureReason: null } as const
  const makeImportWithImage = (image: ImportDetail['image'], over: Partial<ImportDraftDetail> = {}) =>
    makeDetail({ draft: makeDraft({ imageUrl: 'https://cdn.example/pancakes.jpg', ...over }), image })
  const openWith = async (image: ImportDetail['image'], extra: Answers = {}) => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(makeImportWithImage(image)), ...extra })
    if (image) await vi.waitFor(() => expect(app.root.querySelector('[data-import-photo]')).not.toBeNull())
    return app
  }
  const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
  const buildSavingRoutes = (): Answers => ({
    [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
    [`GET ${recipes}/new-recipe`]: () => Response.json(created),
  })
  const keep = (app: App) => app.root.querySelector<HTMLElement>('[data-import-photo-keep] [role="checkbox"]')!
  const saveRecipeInEditor = async (app: App) => {
    await pressAndWait(app.button('Save recipe'))
    return (await posted(app, recipes)[0]!.json()) as NewRecipe
  }

  it('shows the kept preview from our own address with Keep this photo ticked', async () => {
    const app = await openWith(keptImage)

    const photo = app.root.querySelector('[data-import-photo]')!
    expect(photo.getAttribute('data-photo-state')).toBe('kept')
    const img = photo.querySelector('img')!
    expect(img.getAttribute('src')).toBe(`/api/households/${householdId}/imports/${importId}/image?v=abc123`)
    expect(img.getAttribute('width')).toBe('1200')
    expect(keep(app).getAttribute('aria-checked')).toBe('true')
    expect(photo.textContent).toContain('Keep this photo')
    expect(photo.textContent).not.toContain('Copied from the page')
  })

  it('shows a Paprika recipe\'s photo with its alt text and no page to copy it from', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () =>
        Response.json(
          makeDetail({ kind: 'File', url: null, fileName: 'library.paprikarecipes', text: 'Soup', draft: makeDraft({ method: 'PaprikaFile', sourceUrl: null }), image: keptImage }),
        ),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-import-photo]')).not.toBeNull())

    const photo = app.root.querySelector('[data-import-photo]')!
    expect(photo.textContent).not.toContain('From the file.')
    expect(photo.querySelector('img')!.getAttribute('alt')).toBe('The photo from the file')
  })

  it('never shows or fetches the address the page gave for its image', async () => {
    const app = await openWith(keptImage)

    expect(app.root.innerHTML).not.toContain('cdn.example/pancakes.jpg')
    expect([...app.root.querySelectorAll('img')].every((img) => img.getAttribute('src')!.startsWith('/api/'))).toBe(true)
    expect(app.requests.every((request) => !request.url.includes('cdn.example'))).toBe(true)
  })

  it('sends keepPhoto true when it is left ticked and false once it is unticked', async () => {
    const ticked = await openWith(keptImage, buildSavingRoutes())
    expect((await saveRecipeInEditor(ticked)).keepPhoto).toBe(true)

    const unticked = await openWith(keptImage, buildSavingRoutes())
    keep(unticked).click()
    await unticked.settle()
    expect(keep(unticked).getAttribute('aria-checked')).toBe('false')
    expect((await saveRecipeInEditor(unticked)).keepPhoto).toBe(false)
  })

  it('can be reached and changed from the keyboard', async () => {
    const app = await openWith(keptImage)

    keep(app).focus()
    expect(document.activeElement).toBe(keep(app))
    expect(keep(app).tagName).toBe('BUTTON')
  })

  it('shows a quiet wait while the photo is being copied, sends keepPhoto false and shows no picture', async () => {
    const app = await openWith({ state: 'Fetching', width: 0, height: 0, version: '', failureReason: null }, buildSavingRoutes())

    const photo = app.root.querySelector('[data-import-photo]')!
    expect(photo.getAttribute('data-photo-state')).toBe('fetching')
    expect(photo.textContent).toContain("Looking for the page's photo")
    expect(app.root.querySelector('[data-import-photo] img')).toBeNull()
    expect((await saveRecipeInEditor(app)).keepPhoto).toBe(false)
  })

  it('shows one quiet line when the photo could not be copied, and no picture or box', async () => {
    const app = await openWith(
      { state: 'Failed', width: 0, height: 0, version: '', failureReason: 'The page\'s picture is too small to be a photo, so it was not copied.' },
      buildSavingRoutes(),
    )

    const photo = app.root.querySelector('[data-import-photo]')!
    expect(photo.getAttribute('data-photo-state')).toBe('failed')
    expect(photo.textContent).toBe("The page's photo could not be copied.")
    expect(app.root.querySelector('[data-import-photo] img, [data-import-photo-keep]')).toBeNull()
    expect((await saveRecipeInEditor(app)).keepPhoto).toBe(false)
  })

  it('shows nothing and sends nothing about a photo for an import that has none', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(makeDetail()),
      ...buildSavingRoutes(),
    })

    expect(app.root.querySelector('[data-import-photo]')).toBeNull()
    expect('keepPhoto' in (await saveRecipeInEditor(app))).toBe(false)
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
