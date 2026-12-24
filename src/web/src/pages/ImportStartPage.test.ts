import 'fake-indexeddb/auto'
import { File as NodeFile } from 'node:buffer'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FoundRecipeDetail, ImportDetail, ImportListItem, ImportState } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { findDialog, findRequests, readText } from '@/test/queries'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const imports = `/api/households/${householdId}/imports`
const files = `${imports}/files`
const parentId = '44444444-0000-4000-8000-000000000001'
const childId = '44444444-0000-4000-8000-000000000002'
const base = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
}
const makeRefusal = (status: number, slug: string, detail: string) =>
  Response.json({ type: `urn:kungfood:problem:${slug}`, title: slug, status, detail }, { status, headers: { 'Content-Type': 'application/problem+json' } })

const makeItem = (id: string, state: ImportState, over: Partial<ImportListItem> = {}): ImportListItem => ({
  id,
  kind: 'File',
  state,
  name: 'cookbook.pdf',
  startedAt: '2026-12-09T10:00:00Z',
  failure: null,
  parentId: null,
  partIndex: null,
  recipeId: null,
  fileName: 'cookbook.pdf',
  linesToCheck: null,
  recipesFound: null,
  recipesLeft: null,
  ...over,
})
const makeFound = (index: number, title: string): FoundRecipeDetail => ({ index, title, ingredientLines: 4, steps: 2, preview: ['2 cups flour', '3 eggs'] })
const found = [makeFound(0, 'Lentil Soup'), makeFound(1, 'Pear Tart'), makeFound(2, 'Beet Salad')]
const makeDetail = (over: Partial<ImportDetail> = {}): ImportDetail => ({
  id: parentId,
  url: null,
  state: 'NeedsChoice',
  startedBy: cook.id,
  startedAt: '2026-12-09T10:00:00Z',
  failure: null,
  snapshot: null,
  draft: null,
  duplicates: [],
  kind: 'File',
  fileName: 'cookbook.pdf',
  found,
  children: [],
  ...over,
})
const queued = (id = parentId) => Response.json(makeDetail({ id, state: 'Queued', found: null }), { status: 202 })

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, () => Response>
const mounted: App[] = []

async function open(path = '/recipes/import', answers: Answers = {}) {
  const app = await mountRoutedApp(path, { ...base, ...answers })
  mounted.push(app)
  await app.settle()
  if (/^\/recipes\/import($|[?#])/.test(path)) {
    await waitForRequest(app, 'GET', imports)
    const listed: unknown[] = await (answers[`GET ${imports}`]?.().json() ?? [])
    if (listed.length > 0) await vi.waitFor(() => expect(app.root.querySelector('[data-import-queue]')).not.toBeNull())
  }
  await app.settle()
  return app
}
/** Waits for a request that goes out only after the household is known. */
async function waitForRequest(app: App, method: string, url: string) {
  await vi.waitFor(() => expect(findRequests(app, method, url).length).toBeGreaterThan(0))
  await app.settle()
  return findRequests(app, method, url)[0]!
}

const box = (app: App) => app.root.querySelector<HTMLElement>('[data-import-box]')!
const field = (app: App) => app.root.querySelector<HTMLTextAreaElement>('textarea[name="box"]')
const says = (app: App) => readText(app.root.querySelector('[data-box-says]'))
const boxButton = (app: App, label: string) => [...box(app).querySelectorAll('button')].find((b) => readText(b) === label)
const filled = () => [...document.body.querySelectorAll('button, a, label')].filter((e) => e.classList.contains('bg-primary'))
const press = async (app: App, target: Element | undefined | null) => {
  ;(target as HTMLElement).click()
  await app.settle()
}
const key = async (app: App, init: KeyboardEventInit) => {
  const event = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true, ...init })
  field(app)!.dispatchEvent(event)
  await app.settle()
  return event
}
const makeFile = (name: string, size = 1000, type = 'application/pdf') => {
  const made = new NodeFile(['%PDF'], name, { type }) as unknown as File
  Object.defineProperty(made, 'size', { value: size })
  return made
}
const choose = async (app: App, ...chosen: File[]) => {
  const input = app.root.querySelector<HTMLInputElement>('input[name="file"]')!
  Object.defineProperty(input, 'files', { value: chosen, configurable: true })
  input.dispatchEvent(new Event('change', { bubbles: true }))
  await app.settle()
}
const drag = (target: Element, type: string, chosen: File[]) => {
  const event = new Event(type, { bubbles: true, cancelable: true })
  Object.defineProperty(event, 'dataTransfer', { value: { files: chosen, types: ['Files'] } })
  target.dispatchEvent(event)
  return event
}
const drop = async (app: App, ...chosen: File[]) => {
  drag(box(app), 'drop', chosen)
  await app.settle()
}

beforeAll(() => Promise.all([import('./ImportPage.vue'), import('./ImportStartPage.vue'), import('./RecipePage.vue')]))

beforeEach(async () => {
  await clearOffline()
  URL.createObjectURL = vi.fn(() => 'blob:card')
  URL.revokeObjectURL = vi.fn()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the page', () => {
  it('is headed Bring in a recipe, leads to writing one and keeps the explanation behind the info button', async () => {
    const app = await open()

    expect(app.root.querySelector('h1')!.textContent).toBe('Bring in a recipe')
    expect(app.root.querySelector('a[href="/recipes/new"]')!.textContent).toContain('Write it yourself')
    expect(app.root.textContent).not.toContain('Nothing is saved until you have checked it.')
    await press(app, app.root.querySelector('[data-import-about]'))
    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')).not.toBeNull())
    const about = document.body.querySelector('[data-info-content]')!.textContent!
    expect(about).toContain('Nothing is saved until you have checked it.')
    expect(about).toContain('exported from the Paprika app (.paprikarecipes), up to 50 MB')
    expect(about).toContain('Put a line that says Ingredients above the ingredients')
    expect(about).not.toContain('Drive')
  })

  it('with nothing in the box offers a file, and no Drive button from a server without Google Drive', async () => {
    const app = await open()

    expect(box(app).textContent).toContain('Choose a file or photo')
    expect(box(app).textContent).toContain('or drop one here')
    expect(box(app).textContent).not.toContain('Drive')
    expect(app.root.querySelector('input[name="camera"]')).toBeNull()
    expect(boxButton(app, 'Get the recipe')).toBeUndefined()
  })

  it('offers Take a photo first on touch, with no word about dropping', async () => {
    stubViewport(390, 'coarse')
    const app = await open()

    expect(app.root.querySelector('input[name="camera"]')!.getAttribute('capture')).toBe('environment')
    expect(box(app).textContent).toContain('Take a photo')
    expect(box(app).textContent).toContain('Choose a file')
    expect(box(app).textContent).not.toContain('or drop one here')
  })
})

describe('a web address in the box', () => {
  it.each(['https://weeknightbowl.example/gnocchi', 'weeknightbowl.example/gnocchi'])('says whose page %s is, and Enter gets it', async (typed) => {
    const app = await open('/recipes/import', { [`POST ${imports}`]: () => queued(), [`GET ${imports}/${parentId}`]: () => queued() })

    app.type(field(app) as unknown as HTMLInputElement, typed)
    await app.settle()
    expect(says(app)).toBe('A page on weeknightbowl.example')
    expect((await key(app, {})).defaultPrevented).toBe(true)

    expect(await (await waitForRequest(app, 'POST', imports)).json()).toEqual({ url: 'https://weeknightbowl.example/gnocchi' })
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${parentId}`))
  })

  it('starts nothing more while the first press is on its way', async () => {
    let answer: (response: Response) => void = () => {}
    const app = await open('/recipes/import', { [`POST ${imports}`]: () => new Promise<Response>((done) => (answer = done)) as unknown as Response })

    app.type(field(app) as unknown as HTMLInputElement, 'weeknightbowl.example/gnocchi')
    await app.settle()
    await key(app, {})
    await key(app, {})
    boxButton(app, 'Get the recipe')!.click()
    await app.settle()

    await waitForRequest(app, 'POST', imports)

    expect(findRequests(app, 'POST', imports)).toHaveLength(1)
    answer(makeRefusal(400, 'import-url-invalid', 'Give the full address of a web page.'))
  })

  it('shows an address the server refuses at the box and moves focus to the field, described by the refusal', async () => {
    const app = await open('/recipes/import', { [`POST ${imports}`]: () => makeRefusal(400, 'import-url-invalid', 'Give the full address of a web page.') })

    app.type(field(app) as unknown as HTMLInputElement, 'weeknightbowl.example/gnocchi')
    await app.settle()
    await press(app, boxButton(app, 'Get the recipe'))

    await vi.waitFor(() => expect(document.activeElement).toBe(field(app)))
    const described = field(app)!.getAttribute('aria-describedby')!.split(' ')
    expect(described.map((id) => document.getElementById(id)?.textContent).join(' ')).toContain('Give the full address of a web page.')
  })

  it('says importing needs a connection when the server cannot be reached', async () => {
    const app = await open()

    app.type(field(app) as unknown as HTMLInputElement, 'weeknightbowl.example/gnocchi')
    await app.settle()
    await press(app, boxButton(app, 'Get the recipe'))

    await expectToast('Importing needs a connection. Try again when you are back online.')
    expect(app.where().fullPath).toBe('/recipes/import')
  })
})

describe('text in the box', () => {
  const pasted = 'Gnocchi\n500 g gnocchi\nhttps://weeknightbowl.example/gnocchi'

  it('counts its lines, leaves Enter to add one, and gets it unchanged', async () => {
    const app = await open('/recipes/import', { [`POST ${imports}`]: () => queued(), [`GET ${imports}/${parentId}`]: () => queued() })

    app.type(field(app) as unknown as HTMLInputElement, pasted)
    await app.settle()
    expect(says(app)).toBe('Pasted text, 3 lines')
    expect((await key(app, {})).defaultPrevented).toBe(false)
    expect(findRequests(app, 'POST', imports)).toHaveLength(0)

    await press(app, boxButton(app, 'Get the recipe'))

    expect(await (await waitForRequest(app, 'POST', imports)).json()).toEqual({ url: null, text: pasted })
  })

  it.each([{ ctrlKey: true }, { metaKey: true }])('gets it with %j and Enter', async (modifier) => {
    const app = await open('/recipes/import', { [`POST ${imports}`]: () => queued(), [`GET ${imports}/${parentId}`]: () => queued() })

    app.type(field(app) as unknown as HTMLInputElement, pasted)
    await app.settle()
    await key(app, modifier)

    await waitForRequest(app, 'POST', imports)

    expect(findRequests(app, 'POST', imports)).toHaveLength(1)
  })

  it('refuses text over 100,000 characters at the box and sends nothing', async () => {
    const app = await open()

    app.type(field(app) as unknown as HTMLInputElement, 'a'.repeat(100_001))
    await app.settle()
    await press(app, boxButton(app, 'Get the recipe'))

    expect(box(app).textContent).toContain('This text is longer than 100,000 characters. Paste a shorter one.')
    expect(findRequests(app, 'POST', imports)).toHaveLength(0)
  })

  it('announces what the box holds politely', async () => {
    const app = await open()
    const status = box(app).querySelector('[data-box-announcement]')!
    expect(status.getAttribute('aria-live')).toBe('polite')

    app.type(field(app) as unknown as HTMLInputElement, 'weeknightbowl.example/gnocchi')

    await vi.waitFor(() => expect(status.textContent).toBe('A page on weeknightbowl.example'))
  })

  it('is emptied by Clear', async () => {
    const app = await open()
    app.type(field(app) as unknown as HTMLInputElement, pasted)
    await app.settle()

    await press(app, boxButton(app, 'Clear'))

    expect(field(app)!.value).toBe('')
    expect(box(app).textContent).toContain('Choose a file or photo')
  })
})

describe('a file in the box', () => {
  it('takes the place of the field, and Clear brings back what was typed with nothing sent', async () => {
    const app = await open()
    app.type(field(app) as unknown as HTMLInputElement, 'Gnocchi\n500 g gnocchi')
    await app.settle()

    await choose(app, makeFile('stew.pdf', 2048))

    expect(field(app)).toBeNull()
    expect(box(app).textContent).toContain('stew.pdf')
    expect(box(app).textContent).toContain('2 KB')
    expect(box(app).textContent).toContain('A scan is sent to an AI model.')

    await press(app, boxButton(app, 'Clear'))

    expect(field(app)!.value).toBe('Gnocchi\n500 g gnocchi')
    expect(findRequests(app, 'POST', files)).toHaveLength(0)
  })

  it('shows a photo with Crop and rotate and says it goes to an AI model', async () => {
    const app = await open()

    await choose(app, makeFile('card.jpg', 1000, 'image/jpeg'))

    expect(box(app).querySelector('[data-import-file-preview] img')!.getAttribute('src')).toBe('blob:card')
    expect(boxButton(app, 'Crop and rotate')).toBeDefined()
    expect(box(app).textContent).toContain('A photo is sent to an AI model.')
  })

  it.each([
    ['chosen', choose],
    ['dropped', drop],
  ])('is posted as multipart when %s, and the import is opened', async (_, give) => {
    const app = await open('/recipes/import', { [`POST ${files}`]: () => queued(), [`GET ${imports}/${parentId}`]: () => queued() })

    await give(app, makeFile('stew.pdf'))
    await press(app, boxButton(app, 'Get the recipe'))

    const request = await waitForRequest(app, 'POST', files)
    expect(request.headers.get('content-type')).toContain('multipart/form-data')
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${parentId}`))
  })

  it.each([
    ['a file of another type', 'stew.doc', 1000, 'Save an old .doc file as .docx or PDF first.'],
    ['an empty file', 'stew.pdf', 0, 'This file is empty. Choose a different one.'],
    ['a file over 10 MB', 'stew.pdf', 11 * 1024 * 1024, 'This file is larger than 10 MB. Choose a smaller one.'],
  ])('refuses %s at the box, dropped or chosen, and sends nothing', async (_, name, size, message) => {
    for (const give of [choose, drop]) {
      const app = await open()
      await give(app, makeFile(name, size))
      await press(app, boxButton(app, 'Get the recipe'))

      expect(box(app).textContent).toContain(message)
      expect(findRequests(app, 'POST', files)).toHaveLength(0)
      app.unmount()
      mounted.pop()
    }
  })

  it('shows what the server says about a file it refuses', async () => {
    const app = await open('/recipes/import', { [`POST ${files}`]: () => makeRefusal(413, 'import-file-too-large', 'The file is larger than 10 MB.') })

    await choose(app, makeFile('stew.pdf'))
    await press(app, boxButton(app, 'Get the recipe'))

    await vi.waitFor(() => expect(box(app).textContent).toContain('The file is larger than 10 MB.'))
  })

  it('outlines the box while one is over it and takes one at a time', async () => {
    const app = await open()

    drag(box(app), 'dragover', [makeFile('a.pdf')])
    await app.settle()
    expect(box(app).hasAttribute('data-drop-over')).toBe(true)

    await drop(app, makeFile('a.pdf'), makeFile('b.pdf'))

    expect(box(app).hasAttribute('data-drop-over')).toBe(false)
    expect(box(app).textContent).toContain('Drop one file at a time.')
    expect(field(app)).not.toBeNull()
  })

  it('dropped beside the box does not take the browser away from the page', async () => {
    const app = await open()

    const event = drag(app.root.querySelector('h1')!, 'drop', [makeFile('a.pdf')])

    expect(event.defaultPrevented).toBe(true)
  })
})

describe('something that only looks like an address', () => {
  it('is refused at the box, by the button or Enter, and nothing is sent', async () => {
    const app = await open()

    app.type(field(app) as unknown as HTMLInputElement, 'https://[')
    await app.settle()
    expect(app.root.querySelector('[data-box-says]')).toBeNull()

    expect((await key(app, {})).defaultPrevented).toBe(true)
    expect(box(app).textContent).toContain('This is not a web address.')

    app.type(field(app) as unknown as HTMLInputElement, 'https://')
    await app.settle()
    await press(app, boxButton(app, 'Get the recipe'))

    expect(box(app).textContent).toContain('This is not a web address.')
    expect(findRequests(app, 'POST', imports)).toHaveLength(0)
  })
})

describe('a refused file', () => {
  it('is announced', async () => {
    const app = await open()
    await choose(app, makeFile('notes.doc'))

    await press(app, boxButton(app, 'Get the recipe'))

    expect(box(app).querySelector('[role="alert"]')!.textContent).toContain('.docx')
  })
})

describe('while the box is being sent', () => {
  const startSlowly = async (file: File) => {
    let answer: () => void = () => {}
    const app = await open('/recipes/import', {
      [`POST ${files}`]: () => new Promise<Response>((done) => (answer = () => done(queued()))) as unknown as Response,
      [`GET ${imports}/${parentId}`]: () => queued(),
    })
    await choose(app, file)
    await press(app, boxButton(app, 'Get the recipe'))
    await waitForRequest(app, 'POST', files)
    return { app, answer: () => answer() }
  }

  it('cannot be cleared, takes no dropped file and no crop', async () => {
    const { app } = await startSlowly(makeFile('card.png', 1000, 'image/png'))

    await drop(app, makeFile('other.pdf'))

    expect((boxButton(app, 'Clear') as HTMLButtonElement).disabled).toBe(true)
    expect(box(app).querySelector('[data-box-file]')!.textContent).toContain('card.png')
    expect(box(app).querySelector('[data-import-file-preview]')!.closest('[inert]')).not.toBeNull()
  })

  it('keeps its words as they were sent, and opens no chooser', async () => {
    const app = await open('/recipes/import?title=Stew&text=Brown+the+onions&url=https%3A%2F%2Fsoup.example%2Fstew', {
      [`POST ${imports}`]: () => new Promise<Response>(() => {}) as unknown as Response,
    })
    await press(app, boxButton(app, 'Get the recipe'))
    await waitForRequest(app, 'POST', imports)
    const input = app.root.querySelector<HTMLInputElement>('input[name="file"]')!
    const opened = vi.spyOn(input, 'click')
    const sent = field(app)!.value

    expect(field(app)!.readOnly).toBe(true)
    expect(field(app)!.disabled).toBe(false)
    expect((boxButton(app, 'Use the shared text instead') as HTMLButtonElement).disabled).toBe(true)
    const queue = app.wrapper.findComponent({ name: 'ImportQueue' }).vm
    queue.$emit('paste')
    queue.$emit('chooseAnother')
    await app.settle()

    expect(field(app)!.value).toBe(sent)
    expect(opened).not.toHaveBeenCalled()
  })

  it('does not take the member to the import once they have left the page', async () => {
    const { app, answer } = await startSlowly(makeFile('stew.pdf'))
    await app.router.push('/recipes')
    await app.settle()

    answer()
    await new Promise((done) => setTimeout(done, 50))
    await app.settle()

    expect(app.where().fullPath).toBe('/recipes')
  })
})

describe('a file arriving in the box', () => {
  const sendButton = (app: App) => boxButton(app, 'Get the recipe')

  it('takes focus to Get the recipe when chosen, dropped or chosen again', async () => {
    const app = await open()

    await choose(app, makeFile('stew.pdf'))
    await vi.waitFor(() => expect(document.activeElement).toBe(sendButton(app)))

    ;(document.activeElement as HTMLElement).blur()
    await choose(app, makeFile('pie.pdf'))
    await vi.waitFor(() => expect(document.activeElement).toBe(sendButton(app)))

    ;(document.activeElement as HTMLElement).blur()
    await drop(app, makeFile('tart.pdf'))
    await vi.waitFor(() => expect(document.activeElement).toBe(sendButton(app)))
  })

  it('leaves focus where it is when a crop replaces it', async () => {
    const app = await open()
    await choose(app, makeFile('card.png', 1000, 'image/png'))
    await vi.waitFor(() => expect(document.activeElement).toBe(sendButton(app)))
    ;(document.activeElement as HTMLElement).blur()

    app.wrapper.findComponent({ name: 'CropPhotoButton' }).vm.$emit('use', makeFile('cropped.png', 900, 'image/png'))
    await app.settle()
    await new Promise((done) => setTimeout(done, 20))

    expect(box(app).textContent).toContain('cropped.png')
    expect(document.activeElement).toBe(document.body)
  })
})

describe('after a send that failed', () => {
  it('lets the box be changed and sent again', async () => {
    const app = await open()
    app.type(field(app) as unknown as HTMLInputElement, 'weeknightbowl.example/gnocchi')
    await app.settle()
    await press(app, boxButton(app, 'Get the recipe'))
    await expectToast('Importing needs a connection.')

    expect(field(app)!.readOnly).toBe(false)
    app.type(field(app) as unknown as HTMLInputElement, 'weeknightbowl.example/soup')
    await app.settle()
    await press(app, boxButton(app, 'Get the recipe'))

    await vi.waitFor(() => expect(findRequests(app, 'POST', imports)).toHaveLength(2))
    expect(await findRequests(app, 'POST', imports)[1]!.json()).toEqual({ url: 'https://weeknightbowl.example/soup' })
  })
})

describe('the old addresses', () => {
  it.each(['url', 'text'])('?source=%s puts the cursor in the box', async (source) => {
    const app = await open(`/recipes/import?source=${source}`)

    await vi.waitFor(() => expect(document.activeElement).toBe(field(app)))
  })

  it.each(['file', 'drive'])('?source=%s shows the page', async (source) => {
    const app = await open(`/recipes/import?source=${source}`)

    expect(box(app).textContent).toContain('Choose a file or photo')
  })
})

describe('Not saved yet', () => {
  const rows = (app: App) => [...app.root.querySelectorAll<HTMLElement>('[data-import-item]')]
  const action = (row: Element) => row.querySelector<HTMLElement>('[data-import-action]')
  const list = (items: ImportListItem[]) => ({ [`GET ${imports}`]: () => Response.json(items) })
  const mixed = [
    makeItem('a', 'Drafted', { name: 'Cornbread', fileName: 'card.jpg', linesToCheck: 2 }),
    makeItem('b', 'NeedsChoice', { recipesFound: 3, recipesLeft: 3 }),
    makeItem('c', 'Failed', { kind: 'Url', name: 'https://www.chefsclub.example/lamb-ragu?x=1', fileName: null, failure: { code: 'BadStatus', message: 'It failed.' } }),
    makeItem('d', 'Queued', { name: 'slow.pdf' }),
  ]

  it('names each import, says its kind and state, and gives one button and a bin', async () => {
    stubViewport(1280, 'fine')
    const app = await open('/recipes/import', list(mixed))

    expect(app.root.querySelector('[data-import-queue] h2')!.textContent).toBe('Not saved yet')
    expect(rows(app).map((row) => readText(row.querySelector('[data-import-status]')))).toEqual([
      'A photo · 2 lines to check',
      'A file · 3 recipes in it',
      "A web page · That site didn't give us the page.",
      'A file · Being read',
    ])
    expect(readText(rows(app)[2]!.querySelector('[data-import-open]'))).toBe('chefsclub.example/lamb-ragu')
    expect(rows(app).map((row) => readText(action(row)) ?? null)).toEqual(['Check it', 'Choose', 'Paste it', null])
    expect(rows(app).map((row) => row.querySelector('[data-discard]') !== null)).toEqual([true, true, true, false])
    expect(action(rows(app)[0]!)!.getAttribute('href')).toBe('/recipes/import/a')
    expect(filled()).toEqual([action(rows(app)[0]!)])
  })

  it('has its filled button only while the box is empty', async () => {
    stubViewport(1280, 'fine')
    const app = await open('/recipes/import', list(mixed))

    app.type(field(app) as unknown as HTMLInputElement, 'weeknightbowl.example/gnocchi')
    await app.settle()

    expect(filled()).toEqual([boxButton(app, 'Get the recipe')])
  })

  it('has no filled button where there is Take a photo', async () => {
    stubViewport(390, 'coarse')
    await open('/recipes/import', list(mixed))

    expect(filled().map((e) => readText(e))).toEqual(['Take a photo'])
  })

  const pasteIt = async (app: App) => {
    await press(app, action(rows(app)[2]!))
    await vi.waitFor(() => expect(document.activeElement).toBe(field(app)))
  }

  it('empties a link from the box and puts the cursor in it on Paste it', async () => {
    const app = await open('/recipes/import', list(mixed))
    app.type(field(app) as unknown as HTMLInputElement, 'chefsclub.example/lamb-ragu')
    await app.settle()

    await pasteIt(app)

    expect(field(app)!.value).toBe('')
  })

  it('keeps a recipe already pasted on Paste it', async () => {
    const app = await open('/recipes/import', list(mixed))
    app.type(field(app) as unknown as HTMLInputElement, 'Lamb ragu\n500 g lamb')
    await app.settle()

    await pasteIt(app)

    expect(field(app)!.value).toBe('Lamb ragu\n500 g lamb')
  })

  it('puts a chosen file aside on Paste it, and the typed text comes back', async () => {
    const app = await open('/recipes/import', list(mixed))
    app.type(field(app) as unknown as HTMLInputElement, 'Lamb ragu\n500 g lamb')
    await app.settle()
    await choose(app, makeFile('stew.pdf'))

    await pasteIt(app)

    expect(field(app)!.value).toBe('Lamb ragu\n500 g lamb')
  })

  it('opens the file chooser on Choose another', async () => {
    const app = await open('/recipes/import', list([makeItem('e', 'Failed', { failure: { code: 'Unreadable', message: 'The file could not be read.' } })]))
    const opened = vi.fn()
    app.root.querySelector('input[name="file"]')!.addEventListener('click', opened)

    await press(app, action(rows(app)[0]!))

    expect(opened).toHaveBeenCalled()
  })

  it('keeps chosen recipes under their file, with no button when they failed', async () => {
    const app = await open('/recipes/import', list([
      makeItem('doc', 'NeedsChoice', { recipesFound: 3, recipesLeft: 1 }),
      makeItem('x', 'Drafted', { name: 'Pear Tart', parentId: 'doc', partIndex: 1, linesToCheck: 0 }),
      makeItem('y', 'Failed', { name: 'Beet Salad', parentId: 'doc', partIndex: 2, failure: { code: 'NothingReadable', message: 'No recipe.' } }),
    ]))

    const group = app.root.querySelector('[data-import-children]')!
    expect([...group.querySelectorAll('[data-import-item]')].map((row) => row.getAttribute('data-import-id'))).toEqual(['x', 'y'])
    expect(action(rows(app)[2]!)).toBeNull()
    expect(readText(action(rows(app)[1]!))).toBe('Check it')
  })

  it('is not there when nothing is waiting', async () => {
    const app = await open('/recipes/import', list([]))
    await vi.waitFor(() => expect(findRequests(app, 'GET', imports)).toHaveLength(1))

    expect(app.root.querySelector('[data-import-queue]')).toBeNull()
  })

  it('reads the list again while an item is being read', async () => {
    let reads = 0
    const app = await open('/recipes/import', {
      [`GET ${imports}`]: () => Response.json([makeItem('a', ++reads > 1 ? 'Drafted' : 'Queued', { linesToCheck: reads > 1 ? 0 : null })]),
    })
    expect(app.root.textContent).toContain('Being read')

    await vi.waitFor(() => expect(app.root.textContent).toContain('Ready to check'), { timeout: 4000 })
  })

  it('asks before discarding, then reads the list again and focuses the heading', async () => {
    let discarded = false
    const app = await open('/recipes/import', {
      [`GET ${imports}`]: () => Response.json(discarded ? [] : [makeItem('a', 'Failed', { name: 'broken.pdf' })]),
      [`DELETE ${imports}/a`]: () => {
        discarded = true
        return new Response(null, { status: 204 })
      },
    })

    await press(app, app.root.querySelector('[data-discard]'))
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.textContent).toContain('broken.pdf')
    expect(findRequests(app, 'DELETE', `${imports}/a`)).toHaveLength(0)
    await press(app, document.body.querySelector('[data-discard-confirm]'))

    await vi.waitFor(() => expect(app.root.querySelector('[data-import-queue]')).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('h1')))
  })

  it.each([
    ['NeedsChoice', 'The saved copy of the file is removed for good; recipes already chosen from it are kept.'],
    ['Drafted', 'The saved copy of the file and the draft are removed for good.'],
  ] as const)('says what discarding one that is %s removes, does nothing when cancelled, and stays with the reason when refused', async (state, words) => {
    const app = await open('/recipes/import', {
      ...list([makeItem('a', state, { linesToCheck: 0 })]),
      [`DELETE ${imports}/a`]: () => makeRefusal(409, 'import-not-discardable', 'This one can not be discarded now.'),
    })
    const inDialog = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => readText(b) === label)

    await press(app, app.root.querySelector('[data-discard]'))
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.textContent).toContain(words)
    await press(app, inDialog('Cancel'))
    expect(findRequests(app, 'DELETE', `${imports}/a`)).toHaveLength(0)

    await press(app, app.root.querySelector('[data-discard]'))
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    await press(app, inDialog('Discard import'))

    await expectToast('can not be discarded now')
    expect(findDialog()).not.toBeNull()
  })

  const discardWithSlowList = async () => {
    let discarded = false
    let answer: (response: Response) => void = () => {}
    const app = await open('/recipes/import', {
      [`GET ${imports}`]: () =>
        discarded ? (new Promise<Response>((done) => (answer = done)) as unknown as Response) : Response.json([makeItem('a', 'Drafted')]),
      [`DELETE ${imports}/a`]: () => {
        discarded = true
        return new Response(null, { status: 204 })
      },
    })
    const bin = app.root.querySelector<HTMLElement>('[data-discard]')!
    bin.focus()
    await press(app, bin)
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    await press(app, document.body.querySelector('[data-discard-confirm]'))
    await vi.waitFor(() => expect(findRequests(app, 'GET', imports).length).toBeGreaterThan(1))
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await new Promise((done) => setTimeout(done, 20))
    return { app, bin, answer: (response: Response) => answer(response) }
  }
  const heading = (app: App) => app.root.querySelector('h1')

  it.each([
    ['was read', () => Response.json([])],
    ['could not be read', () => makeRefusal(500, 'unexpected', 'It broke.')],
  ])('focuses the heading after a discard once the list %s', async (_, list) => {
    const { app, answer } = await discardWithSlowList()

    answer(list())

    await vi.waitFor(() => expect(document.activeElement).toBe(heading(app)))
  })

  it('focuses the heading when the list fails before the dialog has given focus back', async () => {
    let discarded = false
    const app = await open('/recipes/import', {
      [`GET ${imports}`]: () => (discarded ? makeRefusal(500, 'unexpected', 'It broke.') : Response.json([makeItem('a', 'Drafted')])),
      [`DELETE ${imports}/a`]: () => {
        discarded = true
        return new Response(null, { status: 204 })
      },
    })
    const bin = app.root.querySelector<HTMLElement>('[data-discard]')!
    bin.focus()
    await press(app, bin)
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    await press(app, document.body.querySelector('[data-discard-confirm]'))
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await new Promise((done) => setTimeout(done, 50))
    await app.settle()

    expect(document.activeElement).toBe(heading(app))
  })

  it('leaves a member who has moved on where they are after a discard', async () => {
    const { app, answer } = await discardWithSlowList()
    field(app)!.focus()

    answer(Response.json([]))
    await vi.waitFor(() => expect(app.root.querySelector('[data-import-queue]')).toBeNull())
    await app.settle()

    expect(document.activeElement).toBe(field(app))
  })

  it('says the list could not be loaded when the server cannot be reached', async () => {
    const app = await open()

    await vi.waitFor(() => expect(app.root.querySelector('[data-import-queue]')!.textContent).toContain('Importing needs a connection.'))
  })
})

describe('the several recipes of one file', () => {
  const panel = () => document.body.querySelector<HTMLElement>('[data-import-choice]')
  const title = () => readText(findDialog()?.querySelector('h2'))
  const boxes = () => [...document.body.querySelectorAll<HTMLElement>('[data-found-recipe] [role="checkbox"]')]
  const get = () => document.body.querySelector<HTMLButtonElement>('[data-choose]')!
  const queue = () => Response.json([makeItem(parentId, 'NeedsChoice', { recipesFound: 3, recipesLeft: 3 })])
  const answers = (extra: Answers = {}) => ({
    [`GET ${imports}`]: queue,
    [`GET ${imports}/${parentId}`]: () => Response.json(makeDetail()),
    ...extra,
  })
  const openPanel = async (extra: Answers = {}) => {
    const app = await open(`/recipes/import?choose=${parentId}`, answers(extra))
    await vi.waitFor(() => expect(panel()).not.toBeNull())
    await app.settle()
    return app
  }

  it('opens from Choose with every recipe ticked', async () => {
    const app = await open('/recipes/import', answers())
    await press(app, app.root.querySelector('[data-import-action="choose"]'))
    await vi.waitFor(() => expect(boxes()).toHaveLength(3))

    expect(title()).toBe('3 recipes found')
    expect(findDialog()!.textContent).toContain('cookbook.pdf')
    expect(boxes().map((b) => b.getAttribute('aria-checked'))).toEqual(['true', 'true', 'true'])
    expect(readText(get())).toBe('Get 3 recipes')
    expect(findDialog()!.textContent).toContain('4 ingredients, 2 steps')
    expect(findDialog()!.textContent).toContain('2 cups flour, 3 eggs')
    expect(filled()).toEqual([get()])
  })

  it('unticks and ticks all, and cannot get none', async () => {
    const app = await openPanel()

    await press(app, document.body.querySelector('[data-tick-all]'))

    expect(boxes().map((b) => b.getAttribute('aria-checked'))).toEqual(['false', 'false', 'false'])
    expect(get().disabled).toBe(true)
    expect(document.getElementById(get().getAttribute('aria-describedby')!)!.textContent).toBe('Tick at least one recipe.')
    expect(readText(document.body.querySelector('[data-tick-all]'))).toBe('Tick all')

    await press(app, document.body.querySelector('[data-tick-all]'))

    expect(readText(get())).toBe('Get 3 recipes')
  })

  it('gets the ticked ones, closes, and focuses the heading', async () => {
    const app = await openPanel({ [`POST ${imports}/${parentId}/choices`]: () => Response.json([makeDetail({ id: 'x' }), makeDetail({ id: 'y' })], { status: 202 }) })

    await press(app, boxes()[1])
    expect(readText(get())).toBe('Get 2 recipes')
    await press(app, get())

    expect(await findRequests(app, 'POST', `${imports}/${parentId}/choices`)[0]!.json()).toEqual({ indexes: [0, 2] })
    await vi.waitFor(() => expect(panel()).toBeNull())
    expect(app.where().fullPath).toBe('/recipes/import')
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('h1')))
    expect(findRequests(app, 'GET', imports).length).toBeGreaterThan(1)
  })

  const several = () => Response.json([makeDetail({ id: 'x' }), makeDetail({ id: 'y' })], { status: 202 })

  it('says how many were started', async () => {
    const app = await openPanel({ [`POST ${imports}/${parentId}/choices`]: several })

    await press(app, get())

    await expectToast('2 recipes started.')
  })

  it('leaves a member who is typing in the box where they are when the recipes are started', async () => {
    stubViewport(1280, 'fine')
    const { app, answer } = await getSlowly()
    field(app)!.focus()

    answer(several())
    await vi.waitFor(() => expect(panel()).toBeNull())
    await new Promise((done) => setTimeout(done, 50))
    await app.settle()

    expect(document.activeElement).toBe(field(app))
  })

  it('focuses the heading after getting several from a panel a row opened', async () => {
    stubViewport(1280, 'fine')
    const app = await open('/recipes/import', answers({ [`POST ${imports}/${parentId}/choices`]: several }))
    const from = app.root.querySelector<HTMLElement>('[data-import-action="choose"]')!
    from.focus()
    await press(app, from)
    await vi.waitFor(() => expect(boxes()).toHaveLength(3))
    get().focus()

    await press(app, get())

    await vi.waitFor(() => expect(panel()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('h1')))
  })

  const getSlowly = async () => {
    let answer: (response: Response) => void = () => {}
    const app = await openPanel({ [`POST ${imports}/${parentId}/choices`]: () => new Promise<Response>((done) => (answer = done)) as unknown as Response })
    await press(app, get())
    await waitForRequest(app, 'POST', `${imports}/${parentId}/choices`)
    return { app, answer: (response: Response) => answer(response) }
  }
  const cancel = async (app: App) => {
    await press(app, [...findDialog()!.querySelectorAll('button')].find((b) => readText(b) === 'Cancel'))
    await vi.waitFor(() => expect(panel()).toBeNull())
  }

  it.each([
    [1, '1 recipe started.'],
    [2, '2 recipes started.'],
  ])('tells of %i started after the panel was closed, stays, and reads the list again', async (count, words) => {
    const { app, answer } = await getSlowly()
    await cancel(app)
    field(app)!.focus()
    const listed = findRequests(app, 'GET', imports).length

    answer(Response.json(Array.from({ length: count }, (_, at) => makeDetail({ id: `made-${at}` })), { status: 202 }))

    await expectToast(words)
    await vi.waitFor(() => expect(findRequests(app, 'GET', imports).length).toBeGreaterThan(listed))
    expect(app.where().fullPath).toBe('/recipes/import')
    expect(document.activeElement).toBe(field(app))
  })

  it('tells of a failure after the panel was closed', async () => {
    const { app, answer } = await getSlowly()
    await cancel(app)

    answer(makeRefusal(409, 'import-choice-invalid', 'That recipe is already chosen.'))

    await expectToast(/The recipes were not started[\s\S]*That recipe is already chosen/)
  })

  it('does not take a member who has left the page to the import', async () => {
    const { app, answer } = await getSlowly()
    await app.router.push('/recipes')
    await app.settle()

    answer(Response.json([makeDetail({ id: childId })], { status: 202 }))

    await expectToast('1 recipe started.')
    expect(app.where().fullPath).toBe('/recipes')
  })

  it('opened from its own address gives focus back to the heading', async () => {
    const app = await openPanel()

    await cancel(app)

    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('h1')))
  })

  it.each(['[data-import-action="choose"]', '[data-import-open]'])('opened by %s gives focus back to it', async (opener) => {
    const app = await open('/recipes/import', answers())
    const from = app.root.querySelector<HTMLElement>(opener)!
    from.focus()
    await press(app, from)
    await vi.waitFor(() => expect(panel()).not.toBeNull())

    await cancel(app)

    await vi.waitFor(() => expect(document.activeElement).toBe(from))
  })

  it.each([
    [3, '3 recipes found. Choose which to get.'],
    [1, '1 recipe found. Choose which to get.'],
  ])('announces %i found into a status that was there empty', async (count, words) => {
    let answer: () => void = () => {}
    const app = await open(
      `/recipes/import?choose=${parentId}`,
      answers({
        [`GET ${imports}/${parentId}`]: () =>
          new Promise<Response>((done) => (answer = () => done(Response.json(makeDetail({ found: found.slice(0, count) }))))) as unknown as Response,
      }),
    )
    await waitForRequest(app, 'GET', `${imports}/${parentId}`)
    const status = () => panel()!.querySelector('[role="status"][data-found-count]')!
    const before = status()
    expect(before.textContent).toBe('')

    answer()

    await vi.waitFor(() => expect(before.textContent).toBe(words))
    expect(status()).toBe(before)
    expect(before.classList.contains('sr-only')).toBe(true)
  })

  it('cannot ask again between the answer and the page it leads to', async () => {
    const app = await openPanel({ [`POST ${imports}/${parentId}/choices`]: () => Response.json([makeDetail({ id: childId })], { status: 202 }) })
    const release = app.router.beforeEach(() => new Promise<boolean>(() => {}))

    await press(app, get())
    await new Promise((done) => setTimeout(done, 20))
    await press(app, get())
    release()

    expect(get().disabled).toBe(true)
    expect(findRequests(app, 'POST', `${imports}/${parentId}/choices`)).toHaveLength(1)
  })

  it.each([
    ['recipes started', () => Response.json([makeDetail({ id: 'x' }), makeDetail({ id: 'y' })], { status: 202 }), /2 recipes started\./],
    ['a failure', () => makeRefusal(409, 'import-choice-invalid', 'That recipe is already chosen.'), /That recipe is already chosen/],
  ])('tells of %s for one file and leaves the panel of another alone', async (_, response, words) => {
    stubViewport(1280, 'fine')
    const otherId = '44444444-0000-4000-8000-000000000003'
    let answer: (response: Response) => void = () => {}
    const app = await openPanel({
      [`GET ${imports}`]: () =>
        Response.json([
          makeItem(parentId, 'NeedsChoice', { recipesFound: 3, recipesLeft: 3 }),
          makeItem(otherId, 'NeedsChoice', { name: 'other.pdf', fileName: 'other.pdf', recipesFound: 3, recipesLeft: 3 }),
        ]),
      [`GET ${imports}/${otherId}`]: () => Response.json(makeDetail({ id: otherId, fileName: 'other.pdf' })),
      [`POST ${imports}/${parentId}/choices`]: () => new Promise<Response>((done) => (answer = done)) as unknown as Response,
    })
    await press(app, get())
    await waitForRequest(app, 'POST', `${imports}/${parentId}/choices`)
    await press(app, app.root.querySelector(`[data-import-id="${otherId}"] [data-import-action="choose"]`))
    await vi.waitFor(() => expect(findDialog()?.textContent).toContain('other.pdf'))
    await vi.waitFor(() => expect(boxes()).toHaveLength(3))

    answer(response())

    await expectToast(words)
    expect(app.where().query.choose).toBe(otherId)
    expect(findDialog()!.textContent).toContain('other.pdf')
  })

  it('tells of a refused choice once', async () => {
    const app = await openPanel({ [`POST ${imports}/${parentId}/choices`]: () => makeRefusal(409, 'import-choice-invalid', 'That recipe is already chosen.') })

    await press(app, get())
    await expectToast(/That recipe is already chosen/)
    await new Promise((done) => setTimeout(done, 50))

    expect(readToasts()).toHaveLength(1)
  })

  it('opens the page of an import that no longer waits for a choice', async () => {
    const app = await open(`/recipes/import?choose=${parentId}`, { [`GET ${imports}`]: () => Response.json([]), [`GET ${imports}/${parentId}`]: () => queued() })

    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${parentId}`))
  })

  it('takes the place of the browser button panel, and gives way to it', async () => {
    stubViewport(1280, 'fine')
    const app = await open('/recipes/import', answers())
    const bookmark = () => document.body.querySelector('[data-bookmark-panel]')
    await press(app, app.root.querySelector('[data-import-bookmark]'))
    await vi.waitFor(() => expect(bookmark()).not.toBeNull())

    await press(app, app.root.querySelector('[data-import-action="choose"]'))
    await vi.waitFor(() => expect(panel()).not.toBeNull())
    await vi.waitFor(() => expect(bookmark()).toBeNull())

    await press(app, app.root.querySelector('[data-import-bookmark]'))
    await vi.waitFor(() => expect(bookmark()).not.toBeNull())
    await vi.waitFor(() => expect(panel()).toBeNull())
  })

  const discardRow = async (app: App, id: string) => {
    await press(app, app.root.querySelector(`[data-import-id="${id}"] [data-discard]`))
    await vi.waitFor(() => expect(document.body.querySelector('[data-discard-confirm]')).not.toBeNull())
    await press(app, document.body.querySelector('[data-discard-confirm]'))
    await waitForRequest(app, 'DELETE', `${imports}/${id}`)
  }
  const gone = () => new Response(null, { status: 204 })

  it('closes when the import it shows is discarded from its row', async () => {
    const app = await openPanel({ [`DELETE ${imports}/${parentId}`]: gone })

    await discardRow(app, parentId)

    await vi.waitFor(() => expect(panel()).toBeNull())
    expect(app.where().fullPath).toBe('/recipes/import')
  })

  it('offers a recipe again once it is discarded, keeping the other ticks', async () => {
    let discarded = false
    const child = makeItem(childId, 'Drafted', { parentId, partIndex: 1, name: 'Pear Tart' })
    const app = await openPanel({
      [`GET ${imports}`]: () => Response.json([makeItem(parentId, 'NeedsChoice', { recipesFound: 3, recipesLeft: 2 }), child]),
      [`GET ${imports}/${parentId}`]: () => Response.json(makeDetail({ children: discarded ? [] : [child] })),
      [`DELETE ${imports}/${childId}`]: () => {
        discarded = true
        return gone()
      },
    })
    await press(app, boxes()[0])

    await discardRow(app, childId)

    await vi.waitFor(() => expect(boxes()).toHaveLength(3))
    expect(boxes().map((b) => b.getAttribute('aria-checked'))).toEqual(['false', 'true', 'true'])
  })

  it.each([
    ['a mouse', 'fine', 'Gnocchi\n500 g gnocchi'],
    ['touch', 'coarse', ''],
  ] as const)('has the only filled button on the page with %s', async (_, pointer, typed) => {
    stubViewport(1440, pointer)
    const app = await openPanel()

    app.type(field(app) as unknown as HTMLInputElement, typed)
    await app.settle()

    expect(filled()).toEqual([get()])
  })

  it('opens the import when one is got', async () => {
    const app = await openPanel({
      [`POST ${imports}/${parentId}/choices`]: () => Response.json([makeDetail({ id: childId, state: 'Fetched' })], { status: 202 }),
      [`GET ${imports}/${childId}`]: () => queued(childId),
    })

    await press(app, boxes()[0])
    await press(app, boxes()[2])
    expect(readText(get())).toBe('Get 1 recipe')
    await press(app, get())

    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${childId}`))
  })

  it('reads it all as one recipe and opens it', async () => {
    const app = await openPanel({
      [`POST ${imports}/${parentId}/choices`]: () => Response.json([makeDetail({ id: childId, state: 'Fetched' })], { status: 202 }),
      [`GET ${imports}/${childId}`]: () => queued(childId),
    })

    await press(app, document.body.querySelector('[data-import-whole-about]'))
    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')?.textContent).toContain('Use this if the file is really one recipe in several parts'))
    await press(app, document.body.querySelector('[data-import-whole]'))

    expect(await findRequests(app, 'POST', `${imports}/${parentId}/choices`)[0]!.json()).toEqual({ whole: true })
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${childId}`))
  })

  it('lists what a Paprika file left out and offers no whole-file reading', async () => {
    await openPanel({
      [`GET ${imports}/${parentId}`]: () => Response.json(makeDetail({ skipped: [{ name: 'junk', reason: 'It is not JSON text.' }] })),
    })

    const leftOut = [...document.body.querySelectorAll('[data-skipped] h3, [data-skipped-entry] p')].map((e) => readText(e))
    expect(leftOut).toEqual(['Left out', 'junk', 'It is not JSON text.'])
    expect(document.body.querySelector('[data-import-whole]')).toBeNull()
  })

  it('lists the ones already chosen below, and follows them while they are read', async () => {
    let reads = 0
    await openPanel({
      [`GET ${imports}/${parentId}`]: () =>
        Response.json(makeDetail({ children: [makeItem(childId, ++reads > 1 ? 'Drafted' : 'Queued', { parentId, partIndex: 0, name: 'Lentil Soup', linesToCheck: reads > 1 ? 0 : null })] })),
    })

    expect(document.body.querySelector('[data-chosen]')!.textContent).toContain('Already chosen')
    expect(document.body.querySelector('[data-chosen]')!.textContent).toContain('Being read')
    expect(boxes()).toHaveLength(2)
    await vi.waitFor(() => expect(document.body.querySelector('[data-chosen]')!.textContent).toContain('Ready to check'), { timeout: 4000 })
    expect(boxes()).toHaveLength(2)
  })

  it('says why the server refused the choice', async () => {
    const app = await openPanel({ [`POST ${imports}/${parentId}/choices`]: () => makeRefusal(409, 'import-has-no-choice', 'This import is not waiting for a choice of recipes.') })

    await press(app, get())

    await vi.waitFor(() => expect(readToasts().join(' ')).toContain('This import is not waiting for a choice of recipes.'))
  })

  it('says when there is no such import', async () => {
    await open(`/recipes/import?choose=${parentId}`, { [`GET ${imports}/${parentId}`]: () => makeRefusal(404, 'no-such-import', 'No.') })

    await vi.waitFor(() => expect(title()).toBe('Import not found'))
  })

  it('opens over the page from its own address, and closing does not bring it back with Back', async () => {
    const app = await open('/recipes', { ...answers(), 'GET /api/households': () => Response.json([household]) })
    await app.router.push(`/recipes/import/${parentId}`)
    await vi.waitFor(() => expect(panel()).not.toBeNull())
    expect(app.where().fullPath).toBe(`/recipes/import?choose=${parentId}`)
    await app.settle()

    await press(app, [...findDialog()!.querySelectorAll('button')].find((b) => readText(b) === 'Cancel'))

    await vi.waitFor(() => expect(panel()).toBeNull())
    expect(app.where().fullPath).toBe('/recipes/import')
    app.router.back()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
  })
})

describe('the button for your browser', () => {
  const trigger = (app: App) => app.root.querySelector<HTMLElement>('[data-import-bookmark]')!
  const panel = () => document.body.querySelector<HTMLElement>('[data-bookmark-panel]')
  const openPanel = async (path = '/recipes/import') => {
    const app = await open(path, { [`GET ${imports}`]: () => Response.json([]) })
    if (!path.includes('#')) await press(app, trigger(app))
    await vi.waitFor(() => expect(panel()).not.toBeNull())
    return app
  }

  it('is a line at the foot that opens the steps, with a link to drag', async () => {
    stubViewport(1280, 'fine')
    const app = await open('/recipes/import')
    expect(readText(trigger(app))).toBe("Site won't let us in? Add a button to your browser")
    expect(panel()).toBeNull()

    await press(app, trigger(app))
    await vi.waitFor(() => expect(panel()).not.toBeNull())

    expect(readText(findDialog()!.querySelector('h2'))).toBe('A button for your browser')
    expect(panel()!.textContent).toContain('For sites that block us or need you to sign in.')
    expect([...panel()!.querySelectorAll('li')].map((li) => readText(li.querySelector('[data-step]')))).toEqual([
      'Drag this to your bookmarks bar.',
      'Open a recipe on any site.',
      'Press the bookmark, then Get the recipe.',
    ])
    const link = panel()!.querySelector<HTMLAnchorElement>('a[data-bookmark-link]')!
    expect(readText(link)).toBe('Send to Kung Food')
    expect(link.getAttribute('href')).toMatch(/^javascript:/)
    expect(decodeURIComponent(link.getAttribute('href')!)).toContain(window.location.origin)
    expect(decodeURIComponent(link.getAttribute('href')!)).toContain('/recipes/import/from-browser')
    expect(link.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }))).toBe(false)
    expect(findDialog()!.textContent).toContain('Copy the code instead')
  })

  it('without a mouse says to save the code as a bookmark and has no link', async () => {
    stubViewport(390, 'coarse')
    await openPanel()

    expect(panel()!.textContent).toContain("Copy this code and save it as a bookmark's address.")
    expect(panel()!.querySelector('a[data-bookmark-link]')).toBeNull()
  })

  it('copies the address the link has and says so', async () => {
    stubViewport(1280, 'fine')
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, clipboard: { writeText } })
    const app = await openPanel()

    await press(app, document.body.querySelector('[data-bookmark-copy]'))

    expect(writeText).toHaveBeenCalledWith(panel()!.querySelector('a[data-bookmark-link]')!.getAttribute('href'))
    await vi.waitFor(() => expect(readToasts()).toEqual(['Copied.']))
  })

  it('shows the code selected in a field when the clipboard refuses', async () => {
    vi.stubGlobal('navigator', { ...navigator, clipboard: { writeText: vi.fn().mockRejectedValue(new Error('no')) } })
    const app = await openPanel()

    await press(app, document.body.querySelector('[data-bookmark-copy]'))

    await vi.waitFor(() => expect(panel()!.querySelector<HTMLInputElement>('[data-bookmark-code]')).not.toBeNull())
    const code = panel()!.querySelector<HTMLInputElement>('[data-bookmark-code]')!
    expect(code.readOnly).toBe(true)
    expect(code.value).toMatch(/^javascript:/)
    expect(panel()!.textContent).toContain('It is selected')
  })

  it('opens from #bookmark, and closing takes the mark off the address', async () => {
    const app = await openPanel('/recipes/import#bookmark')

    await press(app, findDialog()!.querySelector('[aria-label="Close"]'))

    await vi.waitFor(() => expect(panel()).toBeNull())
    expect(app.where().fullPath).toBe('/recipes/import')
    await vi.waitFor(() => expect(document.activeElement).toBe(trigger(app)))
  })
})
