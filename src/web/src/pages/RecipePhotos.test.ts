import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail, RecipePhotoDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { decodePhoto, encodeCrop } from '@/features/photo-edit/photoCanvas'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

vi.mock('@/features/photo-edit/photoCanvas', () => ({
  decodePhoto: vi.fn(async () => ({ width: 1000, height: 800, close() {} })),
  drawPreview: vi.fn(),
  encodeCrop: vi.fn(async () => new File(['cropped'], 'cropped.jpg', { type: 'image/jpeg' })),
}))

const recipePath = `/api/households/${householdId}/recipes/${soupId}`
const photoPath = `${recipePath}/photo`
const listPath = `/api/households/${householdId}/recipes`
const red = 'LfTI:j|cfQ|c|csUfQsUfQfQfQfQ'

const ready: RecipePhotoDetail = {
  state: 'Ready',
  width: 1536,
  height: 2040,
  placeholder: red,
  version: 'abc123',
  variants: [
    { edge: 640, width: 482, height: 640 },
    { edge: 320, width: 241, height: 320 },
  ],
  failureReason: null,
}
const processing: RecipePhotoDetail = { ...ready, state: 'Processing', placeholder: null, variants: [] }
const failed: RecipePhotoDetail = {
  ...processing,
  state: 'Failed',
  failureReason: 'The photo could not be read. Try another one.',
}

let detail: RecipeDetail
let listed: unknown[] = []
const makeWithPhoto = (photo?: RecipePhotoDetail): RecipeDetail => ({ ...soup, ...(photo ? { photo } : {}) })

const answers = (extra: Record<string, () => Response> = {}) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${recipePath}`]: () => Response.json(detail),
  [`GET ${listPath}`]: () => Response.json(listed),
  ...extra,
})

const mounted: { stop: () => void; unmount: () => void }[] = []

async function openRecipe(extra: Record<string, () => Response> = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(`/recipes/${soupId}`, answers(extra), true)
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.textContent).toContain('Lentil soup'))
  return app
}

function stubPointer(coarse: boolean) {
  const base = window.matchMedia
  vi.stubGlobal('matchMedia', (query: string) =>
    query.includes('pointer: coarse') ? { matches: coarse, media: query, addEventListener() {}, removeEventListener() {} } : base(query),
  )
}

async function openEditor(extra: Record<string, () => Response> = {}, coarse = false) {
  stubViewport(1360)
  stubPointer(coarse)
  const app = await mountRoutedApp(`/recipes/${soupId}/edit`, answers(extra), true)
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-photo]')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof openRecipe>>
const area = (app: App) => app.root.querySelector<HTMLElement>('[data-recipe-photo]')!
const state = (app: App) => area(app).getAttribute('data-photo-state')
const requests = (app: App, method: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === photoPath)

function choosePhoto(app: App, file: File) {
  const input = area(app).querySelector<HTMLInputElement>('input[type="file"]')!
  Object.defineProperty(input, 'files', { value: [file], configurable: true })
  input.dispatchEvent(new Event('change', { bubbles: true }))
}

beforeEach(async () => {
  detail = makeWithPhoto()
  listed = []
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => {
    app.stop()
    app.unmount()
  })
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the photo on a recipe', () => {
  it('shows no photo area on the view when the recipe has none, and none for a failed photo', async () => {
    const app = await openRecipe()

    expect(area(app)).toBeNull()
    expect(app.root.querySelector('input[type="file"]')).toBeNull()

    detail = makeWithPhoto(failed)
    const other = await openRecipe()

    expect(area(other)).toBeNull()
  })

  it('lays the header out as the text block, the photo and the rest, with the photo spanning both rows from 640 px', async () => {
    detail = makeWithPhoto(ready)

    const app = await openRecipe()

    const header = app.root.querySelector<HTMLElement>('[data-recipe-header]')!
    expect(header.className).toContain('grid-cols-[minmax(0,1fr)_auto]')
    expect(header.className).toContain('sm:grid-rows-[auto_1fr]')
    const [heading, photo, rest] = [...header.children] as HTMLElement[]
    expect(heading!.querySelector('h1')).not.toBeNull()
    expect(photo).toBe(area(app))
    expect(photo!.className).toContain('sm:row-span-2')
    expect(rest!.querySelector('[data-cooked-this]')).not.toBeNull()
    expect(rest!.className).toContain('col-span-2')
    expect(rest!.className).toContain('sm:row-start-2')
  })

  it('puts the rest at full width when there is no photo', async () => {
    const app = await openRecipe()

    const header = app.root.querySelector<HTMLElement>('[data-recipe-header]')!
    expect([...header.children]).toHaveLength(2)
    expect(header.className).toContain('grid-cols-[minmax(0,1fr)_auto]')
  })

  it('shows a ready photo beside the title with sources built from the real widths and the placeholder behind', async () => {
    detail = makeWithPhoto(ready)

    const app = await openRecipe()

    const picture = area(app).querySelector('picture')!
    const [avif, webp] = [...picture.querySelectorAll('source')]
    const img = picture.querySelector('img')!
    expect(state(app)).toBe('ready')
    expect(avif!.getAttribute('type')).toBe('image/avif')
    expect(avif!.getAttribute('srcset')).toBe(
      `${photoPath}/320.avif?v=abc123 241w, ${photoPath}/640.avif?v=abc123 482w`,
    )
    expect(webp!.getAttribute('srcset')).toContain(`${photoPath}/640.webp?v=abc123 482w`)
    expect(avif!.getAttribute('sizes')).toBeTruthy()
    expect(img.getAttribute('src')).toBe(`${photoPath}/640.webp?v=abc123`)
    expect(img.getAttribute('alt')).toBe('Photo of Lentil soup')
    expect([img.getAttribute('width'), img.getAttribute('height')]).toEqual(['1536', '2040'])
    expect(img.hasAttribute('loading')).toBe(false)
    expect(img.closest('[data-photo-box]')!.getAttribute('style')).toContain('data:image/bmp;base64,')
    expect(app.root.querySelector('h1')!.compareDocumentPosition(area(app)) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('shows a ready photo on the view as a cropped square or 4:3 picture with no picker and no remove button', async () => {
    detail = makeWithPhoto(ready)

    const app = await openRecipe()

    const box = area(app).querySelector('[data-photo-box]')!
    expect(area(app).className).toContain('w-22')
    expect(area(app).className).toContain('sm:w-60')
    expect(area(app).querySelector('[class*="aspect-square"]')!.className).toContain('sm:aspect-4/3')
    expect(box.getAttribute('style')).not.toContain('aspect-ratio')
    expect(area(app).querySelector('img')!.className).toContain('object-cover')
    expect(area(app).querySelector('source')!.getAttribute('sizes')).toBe('(min-width: 40rem) 15rem, 5.5rem')
    expect(area(app).querySelector('input[type="file"]')).toBeNull()
    expect(app.button('Remove photo')).toBeUndefined()
  })

  it('shows the photo in the editor at a modest size with its own shape', async () => {
    detail = makeWithPhoto(ready)

    const app = await openEditor()

    expect(area(app).querySelector('[data-photo-box]')!.getAttribute('style')).toContain('aspect-ratio: 1536 / 2040')
    expect(area(app).querySelector('label')!.textContent).toContain('Change photo')
    expect(app.button('Remove photo')).toBeDefined()
  })

  it('keeps Change photo and Remove photo on one line each, and beside the photo under the title on a phone', async () => {
    detail = makeWithPhoto(ready)

    const app = await openEditor()

    const label = area(app).querySelector('label')!
    expect(label.className).toContain('whitespace-nowrap')
    expect(app.button('Remove photo').className).toContain('whitespace-nowrap')
    expect(area(app).className).toContain('max-sm:contents')
    const actions = area(app).querySelector<HTMLElement>('[data-photo-actions]')!
    expect(actions.contains(label)).toBe(true)
    expect(actions.contains(app.button('Remove photo'))).toBe(true)
    expect(actions.className).toContain('max-sm:col-start-2')
    expect(actions.className).toContain('max-sm:row-start-2')
    expect(area(app).querySelector('[data-photo-box]')!.closest('[data-photo-picture]')!.className).toContain('max-sm:row-start-1')
  })

  it('says the photo is being prepared while it is processing, with the space reserved and no image', async () => {
    detail = makeWithPhoto(processing)

    const app = await openRecipe()

    expect(state(app)).toBe('processing')
    expect(area(app).querySelector('[data-photo-preparing]')!.textContent).toContain('Preparing the photo')
    expect(area(app).querySelector('img')).toBeNull()
    expect(area(app).querySelector('[data-photo-box]')!.className).toContain('aspect-4/3')
  })

  it('says why a photo failed and offers another in the editor', async () => {
    detail = makeWithPhoto(failed)

    const app = await openEditor()

    expect(state(app)).toBe('failed')
    expect(area(app).querySelector('[data-photo-failed]')!.textContent).toContain('The photo could not be read. Try another one.')
    expect(area(app).querySelector('label')!.textContent).toContain('Try another photo')
  })

  it('offers a quiet way to add one in the editor when the recipe has none', async () => {
    const app = await openEditor()

    expect(state(app)).toBe('none')
    expect(area(app).querySelector('label')!.textContent).toContain('Add a photo')
  })
})

describe('a photo change in the editor', () => {
  const created = URL.createObjectURL
  const revoked = vi.fn()
  const makeRefusalResponse = (status: number, detail: string) =>
    Response.json(
      { type: 'urn:kung-food:problem:recipe-photo-invalid', title: 'Not a photo', status, detail },
      { status, headers: { 'Content-Type': 'application/problem+json' } },
    )
  const recipeSaved = () => Response.json({ ...detail, version: 2 })
  const findSentRequests = (app: App) =>
    app.requests.filter((r) => r.method !== 'GET').map((r) => `${r.method} ${new URL(r.url).pathname}`)
  const words = (app: App) => area(app).querySelector('[data-photo-pending-words]')!.textContent
  const jpeg = () => new File(['x'], 'soup.jpg', { type: 'image/jpeg' })

  beforeEach(() => {
    revoked.mockClear()
    URL.createObjectURL = vi.fn(() => 'blob:held-photo')
    URL.revokeObjectURL = revoked
  })
  afterEach(() => {
    URL.createObjectURL = created
  })

  it('holds a chosen photo with a preview and words, and sends nothing', async () => {
    const app = await openEditor()

    choosePhoto(app, jpeg())
    await app.settle()

    expect(area(app).querySelector('img')!.getAttribute('src')).toBe('blob:held-photo')
    expect(words(app)).toContain('New photo, saved when you save the recipe')
    expect(area(app).getAttribute('data-photo-pending')).toBe('new')
    expect(area(app).querySelector('[role="status"][data-photo-pending-words]')).not.toBeNull()
    expect(findSentRequests(app)).toEqual([])
    expect(app.root.textContent).not.toContain('saved as soon as you choose it')
  })

  it('shows the file name in a neutral box for a HEIC file the browser cannot preview', async () => {
    const app = await openEditor()

    choosePhoto(app, new File(['x'], 'soup.heic', { type: 'image/heic' }))
    await app.settle()

    expect(area(app).querySelector('img')).toBeNull()
    expect(area(app).querySelector('[data-photo-preview-name]')!.textContent).toContain('soup.heic')
  })

  it('discards the held photo and goes back to what the recipe has, releasing the preview', async () => {
    detail = makeWithPhoto(ready)
    const app = await openEditor()
    choosePhoto(app, jpeg())
    await app.settle()

    app.button('Discard new photo').click()
    await app.settle()

    expect(area(app).getAttribute('data-photo-pending')).toBe('none')
    expect(state(app)).toBe('ready')
    expect(words(app)).toBe('')
    expect(revoked).toHaveBeenCalledWith('blob:held-photo')
    expect(findSentRequests(app)).toEqual([])
  })

  it('refuses a photo over 15 MB when it is chosen and holds nothing', async () => {
    const app = await openEditor()
    const big = new File(['x'], 'big.jpg', { type: 'image/jpeg' })
    Object.defineProperty(big, 'size', { value: 16 * 1024 * 1024 })

    choosePhoto(app, big)
    await app.settle()

    await expectToast('larger than 15 MB')
    expect(area(app).getAttribute('data-photo-pending')).toBe('none')
    expect(findSentRequests(app)).toEqual([])
  })

  it('asks before leaving with a held photo and sends nothing when the member leaves', async () => {
    const app = await openEditor()
    choosePhoto(app, jpeg())
    await app.settle()
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)

    await app.router.push('/recipes')
    expect(confirm).toHaveBeenCalledOnce()
    expect(app.where().path).toBe(`/recipes/${soupId}/edit`)

    confirm.mockReturnValue(true)
    await app.router.push('/recipes')
    await app.settle()

    expect(app.where().path).toBe('/recipes')
    expect(findSentRequests(app)).toEqual([])
  })

  it('saves the recipe first, then sends the photo with the request header, and goes to the recipe', async () => {
    const app = await openEditor({
      [`PUT ${recipePath}`]: recipeSaved,
      [`PUT ${photoPath}`]: () => Response.json(processing, { status: 202 }),
    })
    app.type(app.input('Title'), 'Red lentil soup')
    choosePhoto(app, jpeg())
    await app.settle()

    app.button('Save recipe').click()
    await vi.waitFor(() => expect(findSentRequests(app)).toEqual([`PUT ${recipePath}`, `PUT ${photoPath}`]))
    const [put] = requests(app, 'PUT')
    expect(put!.headers.get('X-KF-Request')).toBe('1')
    expect(put!.headers.get('Content-Type')).toContain('multipart/form-data')
    expect(await put!.text()).toContain('name="file"')
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
  })

  it('sends only the photo when only the photo changed, so no new version is written', async () => {
    const app = await openEditor({ [`PUT ${photoPath}`]: () => Response.json(processing, { status: 202 }) })
    choosePhoto(app, jpeg())
    await app.settle()

    app.button('Save recipe').click()

    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
    expect(findSentRequests(app)).toEqual([`PUT ${photoPath}`])
  })

  it('marks a photo for removal without a dialog, sends nothing and can put it back', async () => {
    detail = makeWithPhoto(ready)
    const app = await openEditor()

    app.button('Remove photo').click()
    await app.settle()

    expect(document.body.querySelector('[role="dialog"]')).toBeNull()
    expect(words(app)).toContain('The photo will be removed when you save the recipe')
    expect(area(app).getAttribute('data-photo-pending')).toBe('removal')
    expect(findSentRequests(app)).toEqual([])

    app.button('Keep the photo').click()
    await app.settle()

    expect(area(app).getAttribute('data-photo-pending')).toBe('none')
    expect(app.button('Remove photo')).toBeDefined()
  })

  it('replaces a pending removal when a new file is chosen', async () => {
    detail = makeWithPhoto(ready)
    const app = await openEditor()
    app.button('Remove photo').click()
    await app.settle()

    choosePhoto(app, jpeg())
    await app.settle()

    expect(area(app).getAttribute('data-photo-pending')).toBe('new')
  })

  it('removes the photo after the recipe is saved', async () => {
    detail = makeWithPhoto(ready)
    const app = await openEditor({
      [`PUT ${recipePath}`]: recipeSaved,
      [`DELETE ${photoPath}`]: () => new Response(null, { status: 204 }),
    })
    app.button('Remove photo').click()
    await app.settle()
    app.type(app.input('Title'), 'Red lentil soup')

    app.button('Save recipe').click()

    await vi.waitFor(() => expect(findSentRequests(app)).toEqual([`PUT ${recipePath}`, `DELETE ${photoPath}`]))
    expect(requests(app, 'DELETE')[0]!.headers.get('X-KF-Request')).toBe('1')
  })

  it('treats a pending removal as unsaved and sends nothing when the member leaves', async () => {
    detail = makeWithPhoto(ready)
    const app = await openEditor()
    app.button('Remove photo').click()
    await app.settle()
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true)

    await app.router.push('/recipes')
    await app.settle()

    expect(confirm).toHaveBeenCalledOnce()
    expect(findSentRequests(app)).toEqual([])
  })

  it('sends no photo when the recipe is refused, and keeps the photo held', async () => {
    const app = await openEditor({
      [`PUT ${recipePath}`]: () =>
        Response.json(
          { type: 'urn:kungfood:problem:recipe-invalid', title: 'x', status: 400, detail: 'Nope.', field: 'title' },
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })
    app.type(app.input('Title'), 'Red lentil soup')
    choosePhoto(app, jpeg())
    await app.settle()

    app.button('Save recipe').click()

    await expectToast('The recipe was not saved Nope.')
    expect(findSentRequests(app)).toEqual([`PUT ${recipePath}`])
    expect(area(app).getAttribute('data-photo-pending')).toBe('new')
    expect(app.where().path).toBe(`/recipes/${soupId}/edit`)
  })

  it('says the recipe was saved and the photo was not, keeps the photo held and sends only the photo on the next Save', async () => {
    let attempts = 0
    const app = await openEditor({
      [`PUT ${recipePath}`]: recipeSaved,
      [`PUT ${photoPath}`]: () => (++attempts === 1 ? makeRefusalResponse(400, 'That file is not a photo.') : Response.json(processing, { status: 202 })),
    })
    app.type(app.input('Title'), 'Red lentil soup')
    choosePhoto(app, jpeg())
    await app.settle()

    app.button('Save recipe').click()
    await expectToast(/The recipe was saved, but the photo was not.*That file is not a photo\./)
    expect(app.where().path).toBe(`/recipes/${soupId}/edit`)
    expect(area(app).getAttribute('data-photo-pending')).toBe('new')

    app.button('Save recipe').click()

    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
    expect(findSentRequests(app)).toEqual([`PUT ${recipePath}`, `PUT ${photoPath}`, `PUT ${photoPath}`])
  })

  it('lets a new recipe be given a photo, sent to the new recipe after it is created', async () => {
    const created = { ...soup, id: 'new-recipe', title: 'Flatbread', version: 1 }
    const app = await mountRoutedApp(
      '/recipes/new',
      {
        ...answers(),
        [`POST ${listPath}`]: () => Response.json(created, { status: 201 }),
        [`PUT ${listPath}/new-recipe/photo`]: () => Response.json(processing, { status: 202 }),
        [`GET ${listPath}/new-recipe`]: () => Response.json(created),
      },
      true,
    )
    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-photo]')).not.toBeNull())
    expect(area(app).querySelector('label')!.textContent).toContain('Add a photo')
    expect(app.button('Remove photo')).toBeUndefined()
    app.type(app.input('Title'), 'Flatbread')
    app.type(app.input('Ingredient 1'), '2 cups flour')
    choosePhoto(app, jpeg())
    await app.settle()

    app.button('Save recipe').click()

    await vi.waitFor(() => expect(app.where().path).toBe('/recipes/new-recipe'))
    expect(findSentRequests(app)).toEqual([`POST ${listPath}`, `PUT ${listPath}/new-recipe/photo`])
  })
})

describe('photos in the recipe list', () => {
  const makeItem = (id: string, title: string, photo?: RecipePhotoDetail) => ({ id, title, createdAt: '2026-12-01T00:00:00Z', ...(photo ? { photo } : {}) })

  it('shows a square, lazily loaded thumbnail for a ready photo, a drawn cover for none or a failed one, and neither while it is prepared', async () => {
    listed = [makeItem(soupId, 'Lentil soup', ready), makeItem('b', 'Apple pie'), makeItem('c', 'Toast', processing), makeItem('d', 'Stew', failed)]
    stubViewport(1360)

    const app = await mountRoutedApp('/recipes', answers(), true)
    await vi.waitFor(() => expect(app.root.querySelectorAll('main ul li')).toHaveLength(4))

    const rows = [...app.root.querySelectorAll('main ul li')]
    const img = rows[0]!.querySelector('img')!
    expect(img.getAttribute('loading')).toBe('lazy')
    expect(img.getAttribute('alt')).toBe('')
    expect(img.className).toContain('object-cover')
    expect(rows[0]!.querySelector('source')!.getAttribute('srcset')).toContain('241w')
    expect(rows[1]!.querySelector('[data-recipe-thumbnail-empty] [data-recipe-cover="cake"]')).not.toBeNull()
    expect(rows[2]!.querySelector('img')).toBeNull()
    expect(rows[2]!.querySelector('[data-recipe-cover]')).toBeNull()
    expect(rows[3]!.querySelector('[data-recipe-thumbnail-empty] [data-recipe-cover="bowl"]')).not.toBeNull()
    expect(rows.map((r) => r.querySelector('[data-recipe-title]')!.textContent)).toEqual(['Lentil soup', 'Apple pie', 'Toast', 'Stew'])
  })
})

describe('taking, cropping and rotating a photo in the editor', () => {
  const created = URL.createObjectURL
  const jpeg = () => new File(['x'], 'soup.jpg', { type: 'image/jpeg' })
  const camera = (app: App) => app.root.querySelector<HTMLInputElement>('input[name="camera"]')
  const sheet = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  const press = (label: string) =>
    [...sheet()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement | undefined
  const crop = (app: App) => app.button('Crop and rotate')
  const words = (app: App) => area(app).querySelector('[data-photo-pending-words]')!.textContent

  beforeEach(() => {
    URL.createObjectURL = vi.fn(() => 'blob:held-photo')
    URL.revokeObjectURL = vi.fn()
    vi.mocked(decodePhoto).mockClear()
    vi.mocked(encodeCrop).mockClear()
  })
  afterEach(() => {
    URL.createObjectURL = created
  })

  async function openSheet(app: App) {
    choosePhoto(app, jpeg())
    await app.settle()
    crop(app).click()
    await vi.waitFor(() => expect(sheet()!.querySelector('[data-crop-frame]')).not.toBeNull())
  }

  it('offers Take a photo to the rear camera only where the main pointer is coarse', async () => {
    const computer = await openEditor()
    expect(camera(computer)).toBeNull()

    const phone = await openEditor({}, true)
    expect(camera(phone)!.getAttribute('capture')).toBe('environment')
    expect(phone.root.textContent).toContain('Take a photo')
  })

  it('holds the photo taken like a chosen one', async () => {
    const app = await openEditor({}, true)
    const input = camera(app)!
    Object.defineProperty(input, 'files', { value: [jpeg()], configurable: true })
    input.dispatchEvent(new Event('change', { bubbles: true }))
    await app.settle()

    expect(words(app)).toContain('New photo, saved when you save the recipe')
  })

  it('offers Crop and rotate for a held photo it can show, and not before or for a HEIC file', async () => {
    const app = await openEditor()
    expect(crop(app)).toBeUndefined()

    choosePhoto(app, new File(['x'], 'soup.heic', { type: 'image/heic' }))
    await app.settle()
    expect(crop(app)).toBeUndefined()

    choosePhoto(app, jpeg())
    await app.settle()
    expect(crop(app)).toBeDefined()
  })

  it('leaves the held photo as it was on Cancel', async () => {
    const app = await openEditor()
    await openSheet(app)

    press('Cancel')!.click()
    await vi.waitFor(() => expect(sheet()).toBeNull())

    expect(encodeCrop).not.toHaveBeenCalled()
    expect(URL.createObjectURL).toHaveBeenCalledTimes(1)
    expect(area(app).querySelector('img')!.getAttribute('src')).toBe('blob:held-photo')
  })

  it('replaces the held photo with the cropped one on Use photo, and saves it', async () => {
    const app = await openEditor({ [`PUT ${photoPath}`]: () => Response.json(processing, { status: 202 }) })
    await openSheet(app)

    press('Use photo')!.click()
    await vi.waitFor(() => expect(sheet()).toBeNull())
    expect(encodeCrop).toHaveBeenCalledOnce()
    expect(vi.mocked(URL.createObjectURL).mock.calls.at(-1)![0]).toMatchObject({ name: 'cropped.jpg' })

    app.button('Save recipe').click()
    await vi.waitFor(() => expect(requests(app, 'PUT')).toHaveLength(1))
  })

  it('crops to what the focused corner handle was moved to: Shift+Right moves the left edge in by a tenth', async () => {
    const app = await openEditor()
    await openSheet(app)

    const handle = sheet()!.querySelector<HTMLButtonElement>('[aria-label="Top left corner"]')!
    handle.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', shiftKey: true, bubbles: true, cancelable: true }))
    press('Use photo')!.click()
    await vi.waitFor(() => expect(encodeCrop).toHaveBeenCalled())

    const [, turns, frame] = vi.mocked(encodeCrop).mock.calls[0]!
    expect(turns).toBe(0)
    expect(frame.left).toBeCloseTo(0.1)
  })

  it('turns a quarter turn on Rotate left and puts it back on Reset', async () => {
    const app = await openEditor()
    await openSheet(app)

    press('Rotate left')!.click()
    press('Use photo')!.click()
    await vi.waitFor(() => expect(encodeCrop).toHaveBeenCalledTimes(1))
    expect(vi.mocked(encodeCrop).mock.calls[0]![1]).toBe(3)
    await vi.waitFor(() => expect(sheet()).toBeNull())

    crop(app).click()
    await vi.waitFor(() => expect(sheet()!.querySelector('[data-crop-frame]')).not.toBeNull())
    press('Rotate right')!.click()
    press('Reset')!.click()
    press('Use photo')!.click()
    await vi.waitFor(() => expect(encodeCrop).toHaveBeenCalledTimes(2))
    expect(vi.mocked(encodeCrop).mock.calls[1]![1]).toBe(0)
  })

  it('says it cannot open a photo it cannot decode, sends it as it is and offers only Cancel', async () => {
    const app = await openEditor()
    choosePhoto(app, jpeg())
    await app.settle()
    vi.mocked(decodePhoto).mockRejectedValueOnce(new Error('no'))

    crop(app).click()
    await vi.waitFor(() => expect(sheet()!.textContent).toContain('This browser cannot open that photo to crop it. It will be sent as it is.'))

    expect(press('Use photo')).toBeUndefined()
    expect(press('Cancel')).toBeDefined()
  })
})
