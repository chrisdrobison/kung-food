import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ModelUsageDetail, PantryBarcodeLookupDetail, PantryDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const pantryPath = `${base}/pantry`
const freezerId = 'bbbbbbbb-0000-4000-8000-000000000001'
const cupboardId = 'bbbbbbbb-0000-4000-8000-000000000002'
const code = '5000157024671'

const usage: ModelUsageDetail = { modelConfigured: false, budgetSpent: false, serverPaused: false, spentUsd: 0, capUsd: 1, calls: 0, resetsAt: '2027-01-01T00:00:00Z' }

let pantry: PantryDetail
let asked: string[]
let stocked: unknown[]
let searched: string[]

const makeMatched = (over: Partial<PantryBarcodeLookupDetail> = {}): PantryBarcodeLookupDetail => ({
  barcode: code,
  source: 'openFoodFacts',
  food: { foodId: 'rice', name: 'Rice', stockedIn: null },
  productName: 'Basmati rice 1 kg',
  ...over,
})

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

type App = { root: HTMLElement; requests: Request[]; unmount: () => void }
const part = (selector: string) => findDialog()?.querySelector<HTMLElement>(selector) ?? null
const scanButton = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-pantry-scan-open]')

async function openSheet(app: App) {
  await vi.waitFor(() => expect(scanButton(app)).not.toBeNull())
  scanButton(app)!.click()
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
  await vi.waitFor(() => expect(part('[data-pantry-scan-fallback]')).not.toBeNull())
}

function typeNumber(digits: string) {
  const input = findDialog()!.querySelector<HTMLInputElement>('[data-pantry-scan-typing] input')!
  input.value = digits
  input.dispatchEvent(new Event('input', { bubbles: true }))
  findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-scan-look-up]')!.click()
}

const rowSelect = () => findDialog()!.querySelector<HTMLSelectElement>('[data-pantry-put] select')!
const chooseLocation = async (id: string) => {
  rowSelect().value = id
  rowSelect().dispatchEvent(new Event('change', { bubbles: true }))
  await flushPromises()
}
const confirm = () => findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-scan-confirm]')!.click()

let mounted: { unmount: () => void } | null = null

describe('Pantry: scan a barcode', () => {
  beforeEach(() => {
    seedPantryLocations()
    asked = []
    stocked = []
    searched = []
    Object.defineProperty(navigator, 'mediaDevices', {
      value: { getUserMedia: () => Promise.reject(new DOMException('denied', 'NotAllowedError')) },
      configurable: true,
    })
  })

  afterEach(async () => {
    mounted?.unmount()
    mounted = null
    document.body.innerHTML = ''
    Reflect.deleteProperty(navigator, 'mediaDevices')
    await clearOffline()
  })

  async function start(answers: Record<string, () => Response> = { [code]: () => Response.json(makeMatched()) }) {
    const app = await openWith(answers)
    mounted = app
    await openSheet(app)
    return app
  }

  async function openWith(answers: Record<string, () => Response>) {
    stubViewport(1360)
    stubContainerWidth(1120)
    const routes: Record<string, (request: Request) => Response | Promise<Response>> = {}
    for (const [digits, answer] of Object.entries(answers))
      routes[`GET ${pantryPath}/barcodes/${digits}`] = () => {
        asked.push(digits)
        return answer()
      }
    const app = await mountRoutedApp(
      '/pantry',
      {
        'GET /api/auth/me': () => Response.json(cook),
        'GET /api/households': () => Response.json([household]),
        [`GET ${pantryPath}`]: () => Response.json(pantry),
        [`GET ${base}/model-usage`]: () => Response.json(usage),
        [`GET ${base}/foods`]: (request) => {
          searched.push(new URL(request.url).searchParams.get('q') ?? '')
          return Response.json([{ id: 'rice', name: 'Rice', aisle: 'GrainsAndPasta', category: 'Grain' }])
        },
        [`POST ${pantryPath}/stock`]: async (request) => {
          stocked.push(await request.json())
          return Response.json({ ...pantry, version: Number(pantry.version) + 1 })
        },
        ...routes,
      },
      true,
    )
    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-page]')).not.toBeNull())
    return app
  }

  it('is the button when there is no model and the household has a location', async () => {
    const app = await openWith({})
    mounted = app

    await vi.waitFor(() => expect(scanButton(app)).not.toBeNull())
    expect(readText(scanButton(app))).toBe('Scan a barcode')
  })

  it('is not offered when the household has no location', async () => {
    seedPantryLocations(false)
    const app = await openWith({})
    mounted = app

    await vi.waitFor(() => expect(app.requests.some((request) => request.url.endsWith('/model-usage'))).toBe(true))
    expect(scanButton(app)).toBeNull()
  })

  it('offers a photo and typing the number when the camera is refused', async () => {
    await start()

    expect(readText(part('[data-pantry-scan-fallback]'))).toContain('Take a photo')
    const photo = findDialog()!.querySelector<HTMLInputElement>('input[type="file"]')!
    expect(photo.getAttribute('capture')).toBe('environment')
    expect(photo.getAttribute('accept')).toBe('image/*')
    expect(part('[data-pantry-scan-typing]')).not.toBeNull()
  })

  it('shows the food, the product name and a location for a typed number, and puts it in the pantry with the barcode', async () => {
    const app = await start()

    typeNumber(` ${code} `)

    await vi.waitFor(() => expect(part('[data-pantry-put]')).not.toBeNull())
    expect(asked).toEqual([code])
    expect(readText(part('[data-pantry-food-name]'))).toBe('Rice')
    expect(readText(part('[data-pantry-food-note]'))).toBe('Basmati rice 1 kg')
    expect(rowSelect().value).toBe(freezerId)
    expect(stocked).toEqual([])

    await chooseLocation(cupboardId)
    confirm()

    await vi.waitFor(() => expect(stocked).toEqual([{ entries: [{ foodId: 'rice', locationId: cupboardId, barcode: code }] }]))
    await vi.waitFor(() => expect(part('[data-pantry-scan-typing]')).not.toBeNull())
    await vi.waitFor(() => expect(document.body.textContent).toContain('Rice is in Cupboard.'))
    expect(part('[data-pantry-put]')).toBeNull()
    expect(app.requests.filter((request) => request.url.includes('/barcodes/'))).toHaveLength(1)
  })

  it('starts the next scan in the location last chosen in the sheet, and where the pantry already stocks the food', async () => {
    await start({
      [code]: () => Response.json(makeMatched()),
      '96385074': () => Response.json(makeMatched({ barcode: '96385074', food: { foodId: 'peas', name: 'Peas', stockedIn: freezerId }, productName: null })),
      '4006381333931': () => Response.json(makeMatched({ barcode: '4006381333931' })),
    })
    typeNumber(code)
    await vi.waitFor(() => expect(part('[data-pantry-put]')).not.toBeNull())
    await chooseLocation(cupboardId)
    confirm()
    await vi.waitFor(() => expect(part('[data-pantry-scan-typing]')).not.toBeNull())

    typeNumber('4006381333931')
    await vi.waitFor(() => expect(part('[data-pantry-put]')).not.toBeNull())
    expect(rowSelect().value).toBe(cupboardId)
    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-scan-again]')!.click()
    await vi.waitFor(() => expect(part('[data-pantry-scan-typing]')).not.toBeNull())

    typeNumber('96385074')
    await vi.waitFor(() => expect(part('[data-pantry-put]')).not.toBeNull())
    expect(rowSelect().value).toBe(freezerId)
    expect(part('[data-pantry-food-note]')).toBeNull()
  })

  it('drops the result without stocking on Scan again', async () => {
    await start()
    typeNumber(code)
    await vi.waitFor(() => expect(part('[data-pantry-put]')).not.toBeNull())

    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-scan-again]')!.click()

    await vi.waitFor(() => expect(part('[data-pantry-scan-typing]')).not.toBeNull())
    expect(stocked).toEqual([])
    expect(part('[data-pantry-put]')).toBeNull()
  })

  it('offers a product that matched no food as an own item under its name, and puts it in', async () => {
    await start({ [code]: () => Response.json(makeMatched({ food: null, productName: 'Zesty Pickle' })) })
    typeNumber(code)

    await vi.waitFor(() => expect(readText(part('[data-pantry-food-name]'))).toBe('Zesty Pickle'))
    expect(part('[data-pantry-put][data-own-item]')).not.toBeNull()
    expect(readText(part('[data-pantry-food-note]'))).toBe('New item')
    expect(part('[data-pantry-scan-choose]')).toBeNull()
    confirm()

    await vi.waitFor(() => expect(stocked).toEqual([{ entries: [{ name: 'Zesty Pickle', locationId: freezerId, barcode: code }] }]))
    await vi.waitFor(() => expect(document.body.textContent).toContain('Zesty Pickle is in Freezer.'))
  })

  it('changes an own item scanned to a food, searching from its name', async () => {
    await start({ [code]: () => Response.json(makeMatched({ food: null, productName: 'Zesty Pickle' })) })
    typeNumber(code)
    await vi.waitFor(() => expect(part('[data-pantry-change-food]')).not.toBeNull())

    part('[data-pantry-change-food]')!.click()
    await vi.waitFor(() => expect(searched).toEqual(['Zesty Pickle']), { timeout: 2000 })
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-pantry-add-food]')).not.toBeNull(), { timeout: 2000 })
    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-add-food]')!.click()

    await vi.waitFor(() => expect(readText(part('[data-pantry-food-name]'))).toBe('Rice'))
    confirm()
    await vi.waitFor(() => expect(stocked).toEqual([{ entries: [{ foodId: 'rice', locationId: freezerId, barcode: code }] }]))
  })

  it('says no product was found and searches from nothing', async () => {
    await start({ [code]: () => Response.json({ barcode: code, source: 'none', food: null, productName: null }) })
    typeNumber(code)

    await vi.waitFor(() => expect(readText(part('[data-pantry-scan-message]'))).toBe('No product found for this barcode.'))
    part('[data-pantry-scan-choose]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('input[type="search"]')).not.toBeNull())
    expect(findDialog()!.querySelector<HTMLInputElement>('input[type="search"]')!.value).toBe('')
  })

  it('takes words of the member’s own for a barcode with no product', async () => {
    await start({ [code]: () => Response.json({ barcode: code, source: 'none', food: null, productName: null }) })
    typeNumber(code)
    await vi.waitFor(() => expect(part('[data-pantry-scan-choose]')).not.toBeNull())
    part('[data-pantry-scan-choose]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('input[type="search"]')).not.toBeNull())

    const search = findDialog()!.querySelector<HTMLInputElement>('input[type="search"]')!
    search.value = 'hot honey'
    search.dispatchEvent(new Event('input', { bubbles: true }))
    await vi.waitFor(() => expect(part('[data-pantry-typed]')).not.toBeNull(), { timeout: 2000 })
    part('[data-pantry-typed] [data-pantry-add-food]')!.click()
    await vi.waitFor(() => expect(readText(part('[data-pantry-food-name]'))).toBe('hot honey'))
    confirm()

    await vi.waitFor(() => expect(stocked).toEqual([{ entries: [{ name: 'hot honey', locationId: freezerId, barcode: code }] }]))
  })

  it('shows the server’s sentence when Open Food Facts could not be reached, and still lets the member choose the food', async () => {
    await start({ [code]: () => makeProblemResponse(503, 'barcode-lookup-unavailable', 'Open Food Facts could not be reached. Choose the food yourself.') })
    typeNumber(code)

    await vi.waitFor(() => expect(readText(part('[data-pantry-scan-message]'))).toBe('Open Food Facts could not be reached. Choose the food yourself.'))
    expect(part('[data-pantry-scan-choose]')).not.toBeNull()
  })

  it('shows the server’s sentence for an invalid barcode and offers no food to choose', async () => {
    await start({ '12345': () => makeProblemResponse(400, 'pantry-barcode-invalid', 'That is not a valid barcode number.') })
    typeNumber('12345')

    await vi.waitFor(() => expect(readText(part('[data-pantry-scan-message]'))).toBe('That is not a valid barcode number.'))
    expect(part('[data-pantry-scan-choose]')).toBeNull()
    expect(part('[data-pantry-scan-confirm]')).toBeNull()
  })
})
