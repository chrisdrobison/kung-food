import 'fake-indexeddb/auto'
import { File as NodeFile } from 'node:buffer'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ImportDetail, ImportDraftDetail, ImportFailureCode, ImportDraftLineDetail, NewRecipe } from '@/api'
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
  suggestedByAi: false,
  doubtful: false,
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
  aiFilled: { title: false, ingredients: false, steps: false },
  needsAiReview: false,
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

describe('starting an import of a file', () => {
  const pdf = (name = 'stew.pdf', size = 1000) => {
    const made = new NodeFile(['%PDF'], name, { type: 'application/pdf' }) as unknown as File
    Object.defineProperty(made, 'size', { value: size })
    return made
  }
  const choose = (app: App, chosen: File) => {
    const input = app.input('Recipe file')
    Object.defineProperty(input, 'files', { value: [chosen], configurable: true })
    input.dispatchEvent(new Event('change', { bubbles: true }))
  }
  const queued = () => Response.json(detail({ state: 'Queued', kind: 'File', url: null, fileName: 'stew.pdf', draft: null, snapshot: null }), { status: 202 })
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
    expect(about).toContain('a Paprika .paprikarecipes file, up to 50 MB')
    expect(document.body.querySelectorAll('[data-import-review-first]')).toHaveLength(1)
    expect(app.root.querySelectorAll('button[class~="bg-primary"]')).toHaveLength(1)
    expect(app.button('Import file')).toBeTruthy()
    expect(app.button('Import recipe')).toBeUndefined()
  })

  it('switches to the file field when File is chosen', async () => {
    const app = await open('/recipes/import')

    ;[...app.root.querySelectorAll<HTMLElement>('[role="radio"]')].find((r) => r.closest('label')?.textContent?.trim() === 'File')!.click()
    await later(app)

    expect(app.input('Recipe file').type).toBe('file')
    expect(app.button('Import file')).toBeTruthy()
  })

  it('posts the file as multipart and goes to the import by its id', async () => {
    const app = await open('/recipes/import?source=file', {
      [`POST ${files}`]: queued,
      [`GET ${imports}/${importId}`]: () => Response.json(detail({ state: 'Queued', kind: 'File', url: null, draft: null, snapshot: null })),
    })

    choose(app, pdf())
    app.button('Import file').click()
    await later(app)

    const request = posted(app, files)[0]!
    expect(request.headers.get('content-type')).toContain('multipart/form-data')
    expect(await request.text()).toContain('name="file"')
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${importId}`))
  })

  it.each([
    ['no file', undefined, 'Choose a PDF, a Word .docx file, a photo or a Paprika .paprikarecipes file.'],
    ['a file of another type', pdf('stew.doc'), 'Choose a PDF, a Word .docx file, a photo or a Paprika .paprikarecipes file. Save an old .doc file as .docx or PDF first.'],
    ['an empty file', pdf('stew.pdf', 0), 'This file is empty. Choose a different one.'],
    ['a file over 10 MB', pdf('stew.pdf', 10 * 1024 * 1024 + 1), 'This file is larger than 10 MB. Choose a smaller one.'],
  ])('refuses %s on the field, moves focus there and sends nothing', async (_name, chosen, message) => {
    const app = await open('/recipes/import?source=file')

    if (chosen) choose(app, chosen)
    app.button('Import file').click()
    await later(app)

    expect(text(app)).toContain(message)
    expect(app.input('Recipe file').getAttribute('aria-invalid')).toBe('true')
    expect(document.activeElement).toBe(app.input('Recipe file'))
    expect(app.requests.some((r) => r.method === 'POST')).toBe(false)
  })

  it('drops the refusal once another file is chosen', async () => {
    const app = await open('/recipes/import?source=file')
    choose(app, pdf('stew.pdf', 10 * 1024 * 1024 + 1))
    app.button('Import file').click()
    await later(app)

    choose(app, pdf())
    await later(app)

    expect(text(app)).not.toContain('This file is larger than 10 MB.')
    expect(app.input('Recipe file').getAttribute('aria-invalid')).toBeNull()
  })

  it('shows what the server says about a file it refuses on the field', async () => {
    const app = await open('/recipes/import?source=file', {
      [`POST ${files}`]: () => refusal(413, 'import-file-too-large', 'The file is larger than 10 MB.'),
    })

    choose(app, pdf())
    app.button('Import file').click()
    await later(app)

    expect(text(app)).toContain('The file is larger than 10 MB.')
    expect(document.activeElement).toBe(app.input('Recipe file'))
  })

  it('says importing needs a connection when the server cannot be reached', async () => {
    const app = await open('/recipes/import?source=file')

    choose(app, pdf())
    app.button('Import file').click()
    await later(app)

    expect(text(app)).toContain('Importing needs a connection. Try again when you are back online.')
    expect(app.where().fullPath).toBe('/recipes/import?source=file')
  })
})

describe('an import of a file', () => {
  const fileImport = (over: Partial<ImportDetail> = {}) =>
    detail({ kind: 'File', url: null, fileName: 'stew.pdf', snapshot: null, text: 'Stew\n\nIngredients\n1 cup flour', ...over })
  const view = (over: Partial<ImportDetail> = {}) =>
    open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(fileImport(over)) })

  it.each([
    ['Queued', 'Reading the file. A scan or photo is read by AI, which takes longer.'],
    ['Fetched', 'Reading the recipe from the file.'],
  ] as const)('says in words that it is %s', async (state, words) => {
    const app = await view({ state, draft: null })

    expect(app.root.querySelector('[data-progress]')!.textContent).toContain(words)
    expect(text(app)).toContain('stew.pdf')
  })

  it('shows the file name and its text beside the draft, and labels the lines "From the file"', async () => {
    const app = await view({ draft: draft({ method: 'DocumentText', sourceUrl: null }) })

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
    const app = await view({
      fileName: 'library.paprikarecipes',
      text: 'Lentil Soup\n\nIngredients\n2 cups red lentils',
      draft: draft({ method: 'PaprikaFile', sourceUrl: null, suggestedTags: ['Soups', 'Weeknight'] }),
    })

    const panel = app.root.querySelector('[data-source-panel]')!
    expect(panel.querySelector('[data-source-file]')!.textContent).toBe('library.paprikarecipes')
    expect(panel.querySelector('[data-source-method]')).toBeNull()
    expect(panel.querySelector('[data-pasted-text]')!.textContent).toContain('2 cups red lentils')
    expect([...app.root.querySelectorAll('[data-tag-chip] > span')].map((chip) => chip.textContent?.trim())).toEqual(['Soups', 'Weeknight'])
    expect(app.root.querySelector('[data-ai-notice]')).toBeNull()
  })

  it('shows a draft read from a photo with the file name, no text pane, and asks for the confirmation', async () => {
    const app = await view({
      fileName: 'card.jpg',
      text: null,
      draft: draft({ method: 'ImageRead', sourceUrl: null, aiFilled: { title: true, ingredients: true, steps: true }, needsAiReview: true }),
    })

    const panel = app.root.querySelector('[data-source-panel]')!
    expect(panel.querySelector('h2')!.textContent).toBe('The file')
    expect(panel.querySelector('[data-source-file]')!.textContent).toBe('card.jpg')
    expect(panel.querySelector('[data-source-method]')).toBeNull()
    expect(panel.querySelector('[data-pasted-text]')).toBeNull()
    const notice = app.root.querySelector('[data-ai-notice]')!.textContent!
    expect(notice).toContain('AI can be wrong: check the title, the ingredients and the steps against your file.')
    expect(app.root.querySelector('[data-ai-mark="steps"]')!.textContent).toContain('Read by AI')
    expect(app.root.querySelector('[data-ai-confirm] [role="checkbox"]')).not.toBeNull()
    expect(app.root.querySelector('[role="status"]')!.textContent).toContain('Check it against your file')
  })

  it.each([
    ['NeedsModel', 'A photo or a scan is read by an AI model, and that model is not available right now.'],
    ['TooManyPages', 'This scan has more than 10 pages.'],
  ] as const)('shows the plain reason when a file fails as %s', async (code, message) => {
    const app = await view({ state: 'Failed', draft: null, fileName: 'card.jpg', failure: { code, message } })

    expect(text(app)).toContain(message)
    expect(text(app)).toContain('card.jpg')
    expect(app.button('Try again')).toBeUndefined()
  })

  it('shows the file name as text, never as markup', async () => {
    const app = await view({ fileName: '<img src=x>.pdf', draft: draft({ method: 'DocumentText', sourceUrl: null }) })

    expect(app.root.querySelector('[data-source-file]')!.textContent).toBe('<img src=x>.pdf')
    expect(app.root.querySelector('[data-source-panel] img')).toBeNull()
  })

  it('says in the unsplit notice, for a file too, that all the text is in the first step', async () => {
    const app = await view({ draft: draft({ method: 'DocumentText', sourceUrl: null, unsplit: true }) })

    expect(app.root.querySelector('[data-unsplit-notice]')!.textContent).toContain('No Ingredients or Instructions heading was found, so all the text is in the first step.')
  })

  it('shows why it failed and offers Choose another file in place of Try again', async () => {
    const app = await view({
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
    const app = await view({ state: 'Saved', draft: null, recipeId: 'saved-recipe' })

    expect(text(app)).toContain('From the file stew.pdf.')
  })

  it('offers Choose the file again when its recipe was deleted', async () => {
    const app = await view({ state: 'RecipeDeleted', draft: null, recipeDeletedAt: '2026-12-08T11:00:00Z' })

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
    dialog()!.querySelector<HTMLElement>('[data-retry-with-ai-confirm]')!.click()
    await later(app)
  }

  it('has AI read the page again on request and shows the new draft in place of the edited one', async () => {
    let read = false
    const again = draft({
      ingredientGroups: [{ name: 'Batter', lines: [pageLine()] }],
      aiFilled: { title: false, ingredients: true, steps: true },
      needsAiReview: true,
    })
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail(read ? { draft: again } : {})),
      [`POST ${imports}/${importId}/ai-reading`]: () => {
        read = true
        return new Response(null, { status: 204 })
      },
    })
    app.type(app.input('Ingredient 1'), 'something else')

    await confirmRetry(app)

    await vi.waitFor(() => expect(app.input('Name of ingredient group 1').value).toBe('Batter'))
    expect(app.input('Ingredient 1').value).toBe('1 1/2 cups flour, sifted')
    expect(app.root.querySelector('[data-ai-notice]')).not.toBeNull()
  })

  it('says why AI could not read the page again and keeps what the member changed', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail()),
      [`POST ${imports}/${importId}/ai-reading`]: () => refusal(503, 'model-unavailable', 'No model is available right now.'),
    })
    app.type(app.input('Ingredient 1'), 'something else')

    await confirmRetry(app)

    await vi.waitFor(() => expect(dialog()!.textContent).toContain('No model is available right now.'))
    expect(app.input('Ingredient 1').value).toBe('something else')
  })

  it('offers no AI retry for a scan, which AI has read already', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail({ draft: draft({ method: 'ImageRead' }) })),
    })

    expect(app.button('Retry with AI')).toBeUndefined()
  })

  it('gives the review editor no photo picker of its own', async () => {
    const app = await open_()

    expect(app.root.querySelector('[data-recipe-photo]')).toBeNull()
    expect(app.root.querySelector('input[type="file"][name="photo"]')).toBeNull()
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

    expect(app.root.querySelectorAll('[data-parts]')).toHaveLength(1)
    const foods = [...app.root.querySelectorAll<HTMLInputElement>('input[name$=".food"]')]
    app.type(foods[0]!, 'lemon juice')
    await app.settle()
    expect(app.root.querySelector('[data-unsure]')).toBeNull()
  })

  it('flags a doubtful line with words and an icon, shows its original text, and clears the flag when the quantity, unit or food is edited but not the note', async () => {
    const doubtful = pageLine({ text: 'juice of ½ lemon', quantity: null, unit: null, food: 'juice of ½ lemon', note: null, doubtful: true })
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail({ draft: draft({ ingredientGroups: [{ name: null, lines: [pageLine(), doubtful] }] }) })),
    })

    const flagged = app.root.querySelector('[data-doubtful]')!
    expect(flagged.textContent).toContain('Check this line: the app may have read it wrongly.')
    expect(flagged.querySelector('svg, [class*="i-lucide"], span.iconify')).not.toBeNull()
    expect(app.root.querySelector('[data-doubtful] + [data-original]')!.textContent).toContain('juice of ½ lemon')
    expect(app.root.querySelector('[data-unsure]')).toBeNull()

    app.type([...app.root.querySelectorAll<HTMLInputElement>('input[name$=".note"]')][0]!, 'fresh')
    await app.settle()
    expect(app.root.querySelector('[data-doubtful]')).not.toBeNull()

    app.type([...app.root.querySelectorAll<HTMLInputElement>('input[name$=".food"]')][0]!, 'lemon')
    await app.settle()
    expect(app.root.querySelector('[data-doubtful]')).toBeNull()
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
    app.type(foods[0]!, 'lemon juice')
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

describe('an import of a web address that failed where the bookmark helps', () => {
  const failedWith = (code: ImportFailureCode, over: Partial<ImportDetail> = {}) =>
    detail({ state: 'Failed', draft: null, failure: { code, message: 'It failed.' }, ...over })
  const hint = (app: App) => app.root.querySelector('[data-import-bookmark-hint]')

  it.each(['NotAllowedByRobots', 'BadStatus', 'Unreachable', 'TimedOut'] as const)('points to the bookmark after %s', async (code) => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(failedWith(code)) })

    expect(hint(app)!.textContent!.replace(/\s+/g, ' ').trim()).toBe('Open the page yourself and use the bookmark.')
    expect(hint(app)!.querySelector('a')!.getAttribute('href')).toBe('/recipes/import#bookmark')
  })

  it.each(['NothingReadable', 'BlockedAddress', 'TooLarge', 'NotAWebPage'] as const)('does not after %s', async (code) => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(failedWith(code)) })

    expect(hint(app)).toBeNull()
  })

  it('does not for a file or pasted text that failed', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(failedWith('Unreachable', { kind: 'Text', url: null })),
    })

    expect(hint(app)).toBeNull()
  })
})

describe('the import from your browser section of the start page', () => {
  const pointer = (fine: boolean) =>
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
    expect(about).toContain('For a site that refuses Kung Food, or that you have to sign in to.')
    expect(about).toContain('It sends the page you have open. Nothing is sent until you press Import recipe.')
  })

  it('with a mouse offers a draggable link that does nothing when clicked, and a button to copy the code', async () => {
    pointer(true)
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
    pointer(false)
    const app = await open('/recipes/import')

    expect(section(app).textContent).toContain('Copy this code, save it as the address of a bookmark, then press that on any recipe page.')
    expect(section(app).textContent).not.toContain('Drag this')
    expect(section(app).querySelector('a[data-bookmark-link]')).toBeNull()
    expect(section(app).querySelector('[data-bookmark-copy]')).not.toBeNull()
  })

  it('copies the same address the link has and says Copied', async () => {
    pointer(true)
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, clipboard: { writeText } })
    const app = await open('/recipes/import')

    section(app).querySelector<HTMLElement>('[data-bookmark-copy]')!.click()
    await later(app)

    expect(writeText).toHaveBeenCalledWith(section(app).querySelector('a[data-bookmark-link]')!.getAttribute('href'))
    expect(section(app).querySelector('[data-bookmark-copied]')!.textContent).toBe('Copied')
  })

  it('shows the code selected in a field when the clipboard refuses', async () => {
    vi.stubGlobal('navigator', { ...navigator, clipboard: { writeText: vi.fn().mockRejectedValue(new Error('no')) } })
    const app = await open('/recipes/import')

    section(app).querySelector<HTMLElement>('[data-bookmark-copy]')!.click()
    await later(app)

    const field = section(app).querySelector<HTMLInputElement>('[data-bookmark-code]')!
    expect(field.readOnly).toBe(true)
    expect(field.value).toMatch(/^javascript:/)
    expect(section(app).querySelector('[data-bookmark-copied]')!.textContent).toContain('It is selected')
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
      [`GET ${imports}/${importId}`]: () => Response.json(detail({ state: 'Saved', draft: null, recipeId: 'saved-recipe' })),
    })

    expect(app.root.querySelector('h1')!.textContent).toBe('Already saved')
    expect(app.root.querySelector('form')).toBeNull()
    const link = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Open the recipe'))!
    expect(link.getAttribute('href')).toBe('/recipes/saved-recipe')
  })
})

describe('an import whose recipe was deleted', () => {
  const undone = detail({ state: 'RecipeDeleted', draft: null, snapshot: null, recipeDeletedAt: '2026-12-08T11:00:00Z' })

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
      [`POST ${imports}`]: () => Response.json(detail({ id: next, state: 'Queued', draft: null, snapshot: null }), { status: 202 }),
      [`GET ${imports}/${next}`]: () => Response.json(detail({ id: next, state: 'Queued', draft: null, snapshot: null })),
    })

    app.button('Import again').click()
    await later(app)

    expect(await posted(app, imports)[0]!.json()).toEqual({ url: 'https://recipes.example/pancakes' })
    expect(app.where().fullPath).toBe(`/recipes/import/${next}`)
  })

  it('offers Paste again for pasted text, with no address', async () => {
    const pasted = detail({ state: 'RecipeDeleted', url: null, kind: 'Text', draft: null, snapshot: null, recipeDeletedAt: '2026-12-08T11:00:00Z' })
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(pasted) })

    expect(app.root.querySelector('[data-recipe-deleted]')).not.toBeNull()
    expect([...app.root.querySelectorAll('a')].some((a) => a.textContent?.includes('Paste again'))).toBe(true)
    expect(app.button('Import again')).toBeUndefined()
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

describe('a draft a model filled in', () => {
  const aiDraft = () =>
    draft({
      method: 'PageText',
      aiFilled: { title: true, ingredients: true, steps: false },
      needsAiReview: true,
      ingredientGroups: [
        {
          name: null,
          lines: [
            pageLine(),
            pageLine({ text: '– 2 cups rice', quantity: { numerator: 2, denominator: 1 }, unit: 'cup', food: 'rice', note: null, suggestedByAi: true }),
          ],
        },
      ],
    })
  const openAi = (extra: Answers = {}) =>
    open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(detail({ draft: aiDraft() })), ...extra })
  const confirm = (app: App) => app.root.querySelector<HTMLElement>('[data-ai-confirm] [role="checkbox"]')!

  it('says in a notice at the top what AI filled in and that it may be wrong', async () => {
    const app = await openAi()

    const notice = app.root.querySelector('[data-ai-notice]')!.textContent!
    expect(notice).toContain('AI can be wrong: check the title, the ingredients and 1 marked ingredient line against the page.')
  })

  it('marks the title and the ingredients with words and an icon, and not the steps', async () => {
    const app = await openAi()

    for (const part of ['title', 'ingredients']) {
      const mark = app.root.querySelector(`[data-ai-mark="${part}"]`)!
      expect(mark.textContent).toContain('Filled in by AI')
      expect(mark.querySelector('svg, [class*="i-lucide"], span.iconify')).not.toBeNull()
    }
    expect(app.root.querySelector('[data-ai-mark="steps"]')).toBeNull()
  })

  it('marks the line AI read with words and an icon and keeps the original text in view', async () => {
    const app = await openAi()

    const marked = app.root.querySelectorAll('[data-ai-line]')
    expect(marked).toHaveLength(1)
    expect(marked[0]!.textContent).toContain('Suggested by AI')
    expect(marked[0]!.querySelector('svg, [class*="i-lucide"], span.iconify')).not.toBeNull()
    expect(app.root.querySelector('[data-ai-line] + [data-original]')!.textContent).toContain('– 2 cups rice')
  })

  it('blocks saving until the box is ticked: nothing is sent, focus goes to the box and a message says why', async () => {
    const app = await openAi()

    app.button('Save recipe').click()
    await later(app)

    expect(posted(app, recipes)).toHaveLength(0)
    expect(document.activeElement).toBe(confirm(app))
    expect(app.root.querySelector('[data-ai-confirm] [role="alert"]')!.textContent).toContain('tick the box')
  })

  it('sends the confirmation with the save once the box is ticked, and editing a line does not remove the need', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
    const app = await openAi({
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })
    app.type(app.input('Ingredient 2'), '– 3 cups rice')
    await app.settle()
    app.button('Save recipe').click()
    await later(app)
    expect(posted(app, recipes)).toHaveLength(0)

    confirm(app).click()
    await app.settle()
    app.button('Save recipe').click()
    await later(app)

    const body = (await posted(app, recipes)[0]!.json()) as NewRecipe
    expect(body.importId).toBe(importId)
    expect(body.aiReviewed).toBe(true)
  })

  it('shows no notice, marks or box for a draft the page gave on its own, and sends no confirmation', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail()),
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })

    expect(app.root.querySelector('[data-ai-notice], [data-ai-mark], [data-ai-line], [data-ai-confirm]')).toBeNull()
    app.button('Save recipe').click()
    await later(app)

    expect(((await posted(app, recipes)[0]!.json()) as NewRecipe).aiReviewed).toBeUndefined()
  })

  it('moves focus to the box when the server asks for the confirmation', async () => {
    const app = await openAi({
      [`POST ${recipes}`]: () => refusal(409, 'import-needs-ai-review', 'Check them.'),
    })
    confirm(app).click()
    await app.settle()

    app.button('Save recipe').click()
    await later(app)

    expect(posted(app, recipes)).toHaveLength(1)
    expect(document.activeElement).toBe(confirm(app))
  })
})

describe('a draft of a recipe the household already has', () => {
  const existing = '44444444-0000-4000-8000-000000000001'
  const sameSource = { recipeId: existing, title: 'Our pancakes', reason: 'SameSource' as const }
  const similar = { recipeId: '44444444-0000-4000-8000-000000000002', title: 'Fluffy pancakes', reason: 'SimilarContent' as const }
  const openWith = (duplicates: ImportDetail['duplicates'], extra: Answers = {}, over: Partial<ImportDetail> = {}) =>
    open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(detail({ duplicates, ...over })), ...extra })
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

    app.button('Save recipe').click()
    await later(app)

    const body = (await posted(app, recipes)[0]!.json()) as NewRecipe
    expect(body.importId).toBe(importId)
    expect(Object.keys(body).sort()).toEqual(['importId', 'ingredientGroups', 'notes', 'stepGroups', 'title'].sort())
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes/new-recipe'))
  })

  it('opens the existing recipe from the link without saving anything', async () => {
    const app = await openWith([sameSource], { [`GET ${recipes}/${existing}`]: () => Response.json({ ...soup, id: existing }) })

    const link = [...notice(app)!.querySelectorAll('a')].find((a) => a.textContent === 'Our pancakes')!
    link.click()
    await later(app)

    expect(app.where().fullPath).toBe(`/recipes/${existing}`)
    expect(posted(app, recipes)).toHaveLength(0)
  })

  it('leads a link to a recipe that has since gone to the not found page', async () => {
    const app = await openWith([sameSource], {
      [`GET ${recipes}/${existing}`]: () => refusal(404, 'no-such-recipe', 'No such recipe.'),
    })

    await app.router.push(`/recipes/${existing}`)

    await vi.waitFor(() => expect(app.root.querySelector('h1')?.textContent).toBe('Recipe not found'))
  })

  it('shows the duplicate notice before the AI notice when both apply', async () => {
    const app = await openWith(
      [sameSource],
      {},
      { draft: draft({ method: 'PageText', aiFilled: { title: true, ingredients: false, steps: false }, needsAiReview: true }) },
    )

    const order = notice(app)!.compareDocumentPosition(app.root.querySelector('[data-ai-notice]')!)
    expect(order & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })
})

describe('the photo copied from the page', () => {
  const keptImage = { state: 'Kept', width: 1200, height: 800, version: 'abc123', failureReason: null } as const
  const withImage = (image: ImportDetail['image'], over: Partial<ImportDraftDetail> = {}) =>
    detail({ draft: draft({ imageUrl: 'https://cdn.example/pancakes.jpg', ...over }), image })
  const openWith = async (image: ImportDetail['image'], extra: Answers = {}) => {
    const app = await open(`/recipes/import/${importId}`, { [`GET ${imports}/${importId}`]: () => Response.json(withImage(image)), ...extra })
    if (image) await vi.waitFor(() => expect(app.root.querySelector('[data-import-photo]')).not.toBeNull())
    return app
  }
  const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
  const saving = (): Answers => ({
    [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
    [`GET ${recipes}/new-recipe`]: () => Response.json(created),
  })
  const keep = (app: App) => app.root.querySelector<HTMLElement>('[data-import-photo-keep] [role="checkbox"]')!
  const saved = async (app: App) => {
    app.button('Save recipe').click()
    await later(app)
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
          detail({ kind: 'File', url: null, fileName: 'library.paprikarecipes', text: 'Soup', draft: draft({ method: 'PaprikaFile', sourceUrl: null }), image: keptImage }),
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
    const ticked = await openWith(keptImage, saving())
    expect((await saved(ticked)).keepPhoto).toBe(true)

    const unticked = await openWith(keptImage, saving())
    keep(unticked).click()
    await unticked.settle()
    expect(keep(unticked).getAttribute('aria-checked')).toBe('false')
    expect((await saved(unticked)).keepPhoto).toBe(false)
  })

  it('can be reached and changed from the keyboard', async () => {
    const app = await openWith(keptImage)

    keep(app).focus()
    expect(document.activeElement).toBe(keep(app))
    expect(keep(app).tagName).toBe('BUTTON')
  })

  it('shows a quiet wait while the photo is being copied, sends keepPhoto false and shows no picture', async () => {
    const app = await openWith({ state: 'Fetching', width: 0, height: 0, version: '', failureReason: null }, saving())

    const photo = app.root.querySelector('[data-import-photo]')!
    expect(photo.getAttribute('data-photo-state')).toBe('fetching')
    expect(photo.textContent).toContain("Looking for the page's photo")
    expect(app.root.querySelector('[data-import-photo] img')).toBeNull()
    expect((await saved(app)).keepPhoto).toBe(false)
  })

  it('shows one quiet line when the photo could not be copied, and no picture or box', async () => {
    const app = await openWith(
      { state: 'Failed', width: 0, height: 0, version: '', failureReason: 'The page\'s picture is too small to be a photo, so it was not copied.' },
      saving(),
    )

    const photo = app.root.querySelector('[data-import-photo]')!
    expect(photo.getAttribute('data-photo-state')).toBe('failed')
    expect(photo.textContent).toBe("The page's photo could not be copied.")
    expect(app.root.querySelector('[data-import-photo] img, [data-import-photo-keep]')).toBeNull()
    expect((await saved(app)).keepPhoto).toBe(false)
  })

  it('shows nothing and sends nothing about a photo for an import that has none', async () => {
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail()),
      ...saving(),
    })

    expect(app.root.querySelector('[data-import-photo]')).toBeNull()
    expect('keepPhoto' in (await saved(app))).toBe(false)
  })
})

describe('the yield, times and notes of a draft', () => {
  const withFacts = () =>
    open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () =>
        Response.json(
          detail({
            draft: draft({
              yield: 'Serves 4 to 6',
              parsedYield: { amount: { numerator: 4, denominator: 1 }, amountTo: { numerator: 6, denominator: 1 }, unit: 'servings' },
              prepMinutes: 10,
              cookMinutes: 45,
            }),
          }),
        ),
    })

  it('prefills the review editor with the yield, times and notes', async () => {
    const app = await withFacts()

    expect(app.input('Servings').value).toBe('4')
    expect(app.input('Up to (optional)').value).toBe('6')
    expect(app.input('Unit (optional)').value).toBe('servings')
    expect(app.input('Prep, minutes').value).toBe('10')
    expect(app.input('Cook, minutes').value).toBe('45')
    expect(app.input('Total, minutes').value).toBe('')
    expect(app.input('Note 1').value).toBe('Keeps two days.')
  })

  it('no longer says they are not saved', async () => {
    const app = await withFacts()

    expect(app.root.textContent).not.toContain('not saved with the recipe yet')
    expect(app.root.querySelector('[data-source-left-out]')).toBeNull()
  })

  it('sends them when the recipe is saved', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Buttermilk Pancakes' }
    const app = await open(`/recipes/import/${importId}`, {
      [`GET ${imports}/${importId}`]: () => Response.json(detail({ draft: draft({ parsedYield: { amount: { numerator: 4, denominator: 1 }, amountTo: null, unit: 'servings' }, prepMinutes: 10 }) })),
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })
    app.button('Save recipe').click()
    await later(app)

    const body = (await posted(app, recipes)[0]!.json()) as NewRecipe
    expect(body).toMatchObject({ yield: { amount: { numerator: 4, denominator: 1 }, unit: 'servings' }, prepMinutes: 10, notes: ['Keeps two days.'] })
  })
})
