import 'fake-indexeddb/auto'
import { File as NodeFile } from 'node:buffer'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ModelUsageDetail, PantryDetail, PantryPhotoProposalDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { getPhotosRefusal } from '@/features/pantry/pantrySource'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const pantryPath = `${base}/pantry`
const freezerId = 'bbbbbbbb-0000-4000-8000-000000000001'
const cupboardId = 'bbbbbbbb-0000-4000-8000-000000000002'

const makeUsage = (over: Partial<ModelUsageDetail> = {}): ModelUsageDetail => ({ modelConfigured: true, budgetSpent: false, serverPaused: false, spentUsd: 0, capUsd: 1, calls: 0, resetsAt: '2027-01-01T00:00:00Z', ...over })

let pantry: PantryDetail
let proposal: PantryPhotoProposalDetail
let sentPhotos: string[]
let sentReceipts: number
let receiptAnswer: Promise<void> = Promise.resolve()
let stocked: unknown
let stockCalls: number
let searched: string[]

const seedPantryLocations = (locations = true) => {
  pantry = {
    version: 3,
    locations: locations
      ? [
          { id: freezerId, name: 'Freezer', stock: [{ id: 'cccccccc-0000-4000-8000-000000000001', foodId: 'peas', name: 'Peas', state: 'Out' }] },
          { id: cupboardId, name: 'Cupboard', stock: [] },
        ]
      : [],
  }
}

async function open(model: () => Response = () => Response.json(makeUsage()), extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(
    '/pantry',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${pantryPath}`]: () => Response.json(pantry),
      [`GET ${base}/model-usage`]: model,
      [`GET ${base}/foods`]: (request) => {
        searched.push(new URL(request.url).searchParams.get('q') ?? '')
        return Response.json([
          { id: 'flour', name: 'Flour', aisle: 'BakingAndSweeteners', category: 'BakingStaple' },
          { id: 'rice', name: 'Rice', aisle: 'GrainsAndPasta', category: 'Grain' },
        ])
      },
      [`POST ${pantryPath}/photos`]: async (request) => {
        sentPhotos = [...(await request.text()).matchAll(/name="files"/g)].map(() => 'files')
        return Response.json(proposal)
      },
      [`POST ${pantryPath}/receipts`]: async (request) => {
        sentReceipts = [...(await request.text()).matchAll(/name="files"/g)].length
        await receiptAnswer
        return Response.json(proposal)
      },
      [`POST ${pantryPath}/stock`]: async (request) => {
        stockCalls += 1
        stocked = await request.json()
        return Response.json({ ...pantry, version: Number(pantry.version) + 1 })
      },
      ...extra,
    },
    true,
  )
  await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-page]')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof open>>
const offered = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-pantry-photo]')
const receiptOffered = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-pantry-receipt]')
const rowOf = (foodId: string) => findDialog()!.querySelector<HTMLElement>(`[data-pantry-put][data-food-id="${foodId}"]`)!
const selectOf = (foodId: string) => rowOf(foodId).querySelector<HTMLSelectElement>('select')!
const tickOf = (foodId: string) => rowOf(foodId).querySelector<HTMLElement>('[role="checkbox"]')!

function pick(...names: string[]) {
  const input = findDialog()!.querySelector<HTMLInputElement>('input[type="file"]')!
  Object.defineProperty(input, 'files', { value: names.map((name) => new NodeFile(['x'], name)), configurable: true })
  input.dispatchEvent(new Event('change', { bubbles: true }))
}

async function openSheet(app: App) {
  await vi.waitFor(() => expect(offered(app)).not.toBeNull())
  offered(app)!.click()
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

async function readPhotos(...names: string[]) {
  pick(...names)
  await vi.waitFor(() => expect(findDialog()!.querySelector('[data-files-chosen]')).not.toBeNull())
  findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-photo-read]')!.click()
}

let mounted: { unmount: () => void } | null = null

describe('Pantry: add from a photo', () => {
  beforeEach(() => {
    seedPantryLocations()
    proposal = {
      foods: [
        { foodId: 'peas', name: 'Peas', stockedIn: freezerId },
        { foodId: 'flour', name: 'Flour', stockedIn: null },
      ],
      notMatched: ['mystery jar'],
    }
    sentPhotos = []
    sentReceipts = 0
    receiptAnswer = Promise.resolve()
    stocked = undefined
    stockCalls = 0
    searched = []
  })

  afterEach(async () => {
    mounted?.unmount()
    mounted = null
    document.body.innerHTML = ''
    await clearOffline()
  })

  it('is offered with a model, budget left and a location', async () => {
    mounted = await open()

    await vi.waitFor(() => expect(offered(mounted as App)).not.toBeNull())
    expect(readText(offered(mounted as App))).toBe('From a photo')
    expect(readText(receiptOffered(mounted as App))).toBe('From a receipt')
  })

  it.each([
    ['no model is set up', () => Response.json(makeUsage({ modelConfigured: false }))],
    ['the budget is spent', () => Response.json(makeUsage({ budgetSpent: true }))],
    ['the usage cannot be read', () => makeProblemResponse(500, 'boom', 'Broke.')],
  ])('is not offered when %s', async (_why, model) => {
    const app = await open(model)

    await vi.waitFor(() => expect(app.requests.some((request) => request.url.endsWith('/model-usage'))).toBe(true))
    expect(offered(app)).toBeNull()
    expect(receiptOffered(app)).toBeNull()
    mounted = app
  })

  it('is not offered when the household has no location', async () => {
    seedPantryLocations(false)
    const app = await open()

    await vi.waitFor(() => expect(app.requests.some((request) => request.url.endsWith('/model-usage'))).toBe(true))
    expect(offered(app)).toBeNull()
    expect(receiptOffered(app)).toBeNull()
    mounted = app
  })

  it('sends the photos, proposes each food ticked in the place it is stocked or the one chosen, and puts in only the ticked ones on confirm', async () => {
    const app = await open()
    mounted = app
    await openSheet(app)
    const where = findDialog()!.querySelector<HTMLSelectElement>('select')!
    where.value = cupboardId
    where.dispatchEvent(new Event('change', { bubbles: true }))

    await readPhotos('a.jpg', 'b.png')

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-pantry-photo-proposed]')).not.toBeNull())
    expect(sentPhotos).toHaveLength(2)
    expect(stockCalls).toBe(0)
    expect(selectOf('peas').value).toBe(freezerId)
    expect(selectOf('flour').value).toBe(cupboardId)
    expect(tickOf('peas').getAttribute('aria-checked')).toBe('true')
    expect(readText(findDialog()!.querySelector('[data-pantry-photo-not-matched]'))).toContain('mystery jar')

    tickOf('flour').click()
    await vi.waitFor(() => expect(tickOf('flour').getAttribute('aria-checked')).toBe('false'))
    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-photo-confirm]')!.click()

    await vi.waitFor(() => expect(stocked).toEqual({ entries: [{ foodId: 'peas', locationId: freezerId }] }))
    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })

  const findAllResults = (within: Element) => [...within.querySelectorAll<HTMLElement>('[data-pantry-food-result]')]
  const proposed = () => [...findDialog()!.querySelectorAll('[data-pantry-put]')].map((row) => row.getAttribute('data-food-id'))
  const useRice = (within: Element) => within.querySelector<HTMLButtonElement>('[data-food-id="rice"] [data-pantry-add-food]')!.click()
  const confirm = () => findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-photo-confirm]')!.click()

  it('changes a suggested food to another one in its place, keeping its location and the other choices', async () => {
    const app = await open()
    mounted = app
    await openSheet(app)
    await readPhotos('a.jpg')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-pantry-photo-proposed]')).not.toBeNull())
    tickOf('flour').click()
    const location = selectOf('peas')
    location.value = cupboardId
    location.dispatchEvent(new Event('change', { bubbles: true }))

    rowOf('peas').querySelector<HTMLButtonElement>('[data-pantry-change-food]')!.click()
    await vi.waitFor(() => expect(rowOf('peas').querySelector('input[type="search"]')).not.toBeNull())
    const search = rowOf('peas').querySelector<HTMLInputElement>('input[type="search"]')!
    search.value = 'rice'
    search.dispatchEvent(new Event('input', { bubbles: true }))
    await vi.waitFor(() => expect(findAllResults(rowOf('peas')).map((r) => r.getAttribute('data-food-id'))).toEqual(['rice']), { timeout: 2000 })
    useRice(rowOf('peas'))

    await vi.waitFor(() => expect(proposed()).toEqual(['rice', 'flour']))
    expect(tickOf('flour').getAttribute('aria-checked')).toBe('false')
    expect(selectOf('rice').value).toBe(cupboardId)
    expect(findDialog()!.querySelector('input[type="search"]')).toBeNull()
    confirm()
    await vi.waitFor(() => expect(stocked).toEqual({ entries: [{ foodId: 'rice', locationId: cupboardId }] }))
  })

  it('finds a food for a name that matched none, starting from that name, and offers it with the rest', async () => {
    const app = await open()
    mounted = app
    await openSheet(app)
    await readPhotos('a.jpg')
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-pantry-photo-not-matched]')).not.toBeNull())
    const missing = findDialog()!.querySelector('[data-pantry-photo-not-matched]')!

    missing.querySelector<HTMLButtonElement>('[data-pantry-choose-food]')!.click()
    await vi.waitFor(() => expect(findAllResults(missing)).toHaveLength(1), { timeout: 2000 })
    expect(searched).toEqual(['mystery jar'])
    useRice(missing)

    await vi.waitFor(() => expect(proposed()).toEqual(['peas', 'flour', 'rice']))
    expect(findDialog()!.querySelector('[data-pantry-photo-not-matched]')).toBeNull()
    confirm()
    await vi.waitFor(() => expect(stocked).toEqual({ entries: expect.arrayContaining([{ foodId: 'rice', locationId: freezerId }]) }))
  })

  it('says so when no food was found', async () => {
    proposal = { foods: [], notMatched: [] }
    const app = await open()
    mounted = app
    await openSheet(app)

    await readPhotos('a.jpg')

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-pantry-photo-nothing]')).not.toBeNull())
    expect(findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-photo-confirm]')!.disabled).toBe(true)
  })

  it('shows one short sentence when the model refuses and keeps the photos to try again', async () => {
    const app = await open(undefined, {
      [`POST ${pantryPath}/photos`]: () => makeProblemResponse(503, 'model-unavailable', 'No model is available right now.'),
    })
    mounted = app
    await openSheet(app)

    await readPhotos('a.jpg')

    await expectToast('No model is available right now.')
    expect(findDialog()!.querySelector('[data-pantry-photo-choose]')).not.toBeNull()
  })

  it('allows a photo of exactly 20 MB and refuses one byte more', () => {
    const makePhoto = (size: number) => ({ name: 'shelf.jpg', size }) as File
    expect(getPhotosRefusal([makePhoto(20 * 1024 * 1024)])).toBeUndefined()
    expect(getPhotosRefusal([makePhoto(20 * 1024 * 1024 + 1)])).toBe('A photo is larger than 20 MB. Choose a smaller one.')
  })

  it('asks for one to three photos of the kinds the server reads before sending anything', async () => {
    const app = await open()
    mounted = app
    await openSheet(app)

    await readPhotos('a.jpg', 'b.jpg', 'c.jpg', 'd.jpg')
    await expectToast('one to three photos')
    pick('notes.pdf')
    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[data-files-chosen]'))).toBe('notes.pdf'))
    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-photo-read]')!.click()

    await expectToast('JPEG, PNG or HEIC')
    expect(sentPhotos).toEqual([])
  })
})

describe('Pantry: add from a receipt', () => {
  beforeEach(() => {
    seedPantryLocations()
    proposal = {
      foods: [
        { foodId: 'peas', name: 'Peas', stockedIn: freezerId },
        { foodId: 'flour', name: 'Flour', stockedIn: null },
      ],
      notMatched: [],
    }
    sentPhotos = []
    sentReceipts = 0
    receiptAnswer = Promise.resolve()
    stocked = undefined
    stockCalls = 0
    searched = []
  })

  afterEach(async () => {
    mounted?.unmount()
    mounted = null
    document.body.innerHTML = ''
    await clearOffline()
  })

  it('asks for the receipt, waits with its own line, lists the foods ticked and puts them in on confirm', async () => {
    let release = () => {}
    receiptAnswer = new Promise((resolve) => (release = resolve))
    const app = await open()
    mounted = app
    await vi.waitFor(() => expect(receiptOffered(app)).not.toBeNull())
    receiptOffered(app)!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(readText(findDialog()!.querySelector('h2, [data-sheet-title], [role="heading"]'))).toBe('From a receipt')
    expect(readText(findDialog())).toContain('A long receipt can go in up to three photos.')

    await readPhotos('a.jpg', 'b.jpg')

    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[data-pantry-photo-reading]'))).toBe('Reading the receipt…'))
    release()
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-pantry-photo-proposed]')).not.toBeNull())
    expect(sentReceipts).toBe(2)
    expect(sentPhotos).toEqual([])
    expect(tickOf('peas').getAttribute('aria-checked')).toBe('true')
    expect(tickOf('flour').getAttribute('aria-checked')).toBe('true')
    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-photo-confirm]')!.click()

    await vi.waitFor(() =>
      expect(stocked).toEqual({
        entries: [
          { foodId: 'peas', locationId: freezerId },
          { foodId: 'flour', locationId: freezerId },
        ],
      }),
    )
  })
})
