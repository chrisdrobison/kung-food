import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PantryDetail, PantryLocationDetail } from '@/api'
import { useLiveStore } from '@/features/live/useLiveStore'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, problem } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { hubs, resetHubs } from '@/test/liveHubFake'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))

const base = `/api/households/${householdId}`
const pantryPath = `${base}/pantry`
const lid = (n: number) => `bbbbbbbb-0000-4000-8000-00000000000${n}`
const sid = (n: number) => `cccccccc-0000-4000-8000-00000000000${n}`

let pantry: PantryDetail
let nextLocation: number
let nextStock: number
let sent: Record<string, unknown>

const bump = () => {
  pantry = { ...pantry, version: Number(pantry.version) + 1 }
  return Response.json(pantry)
}
const location = (id: string) => pantry.locations.find((l) => l.id === id)!
const stockOf = (id: string) => pantry.locations.flatMap((l) => l.stock).find((s) => s.id === id)!
const peas = (state: 'Have' | 'Low' | 'Out' = 'Have') => ({ id: sid(1), foodId: 'peas', name: 'Peas', state })
const freezer = (stock: PantryLocationDetail['stock'] = []): PantryLocationDetail => ({ id: lid(1), name: 'Freezer', stock })
const cupboard = (): PantryLocationDetail => ({ id: lid(2), name: 'Cupboard', stock: [] })

type Answers = Record<string, (request: Request) => Response | Promise<Response>>

function server(): Answers {
  const routes: Answers = {
    [`GET ${pantryPath}`]: () => Response.json(pantry),
    [`POST ${pantryPath}/locations`]: async (request) => {
      const body = (await request.json()) as { name: string }
      sent.addLocation = body
      if (pantry.locations.some((l) => l.name.toLowerCase() === body.name.trim().toLowerCase()))
        return problem(409, 'pantry-name-taken', 'A location with that name already exists.')
      pantry.locations.push({ id: lid(nextLocation++), name: body.name.trim(), stock: [] })
      return bump()
    },
    [`PUT ${pantryPath}/locations/order`]: async (request) => {
      const body = (await request.json()) as { locationIds: string[] }
      sent.order = body
      pantry.locations = body.locationIds.map(location)
      return bump()
    },
    [`GET ${base}/foods`]: () =>
      Response.json([
        { id: 'peas', name: 'Peas', category: 'Vegetable', aisle: 'Frozen' },
        { id: 'flour', name: 'Flour', category: 'Grain', aisle: 'BakingAndSweeteners' },
      ]),
  }
  for (let n = 1; n <= 3; n++) {
    routes[`DELETE ${pantryPath}/locations/${lid(n)}`] = () => {
      sent.removedLocation = lid(n)
      pantry.locations = pantry.locations.filter((l) => l.id !== lid(n))
      return bump()
    }
    routes[`POST ${pantryPath}/locations/${lid(n)}/stock`] = async (request) => {
      const body = (await request.json()) as { foodId: string; state: 'Have' | 'Low' | 'Out' }
      sent.stock = body
      location(lid(n)).stock.push({ id: sid(nextStock++), foodId: body.foodId, name: body.foodId === 'peas' ? 'Peas' : 'Flour', state: body.state })
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/state`] = async (request) => {
      sent.state = await request.json()
      stockOf(sid(n)).state = (sent.state as { state: 'Have' | 'Low' | 'Out' }).state
      return bump()
    }
    routes[`PUT ${pantryPath}/stock/${sid(n)}/amount`] = async (request) => {
      sent.amount = await request.json()
      stockOf(sid(n)).amount = (sent.amount as { amount: null }).amount
      return bump()
    }
  }
  return routes
}

let mounted: { unmount: () => void } | null = null

async function open(extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(
    '/pantry',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      ...server(),
      ...extra,
    },
    true,
  )
  mounted = app
  return app
}

type App = Awaited<ReturnType<typeof open>>
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const reads = (app: App) => app.requests.filter((r) => r.method === 'GET' && r.url.endsWith('/pantry')).length
const row = (app: App, food: string) => app.root.querySelector<HTMLElement>(`[data-pantry-stock][data-food-id="${food}"]`)
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')

function type(input: HTMLInputElement, value: string) {
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
}

async function addLocation(app: App, name: string) {
  type(app.root.querySelector<HTMLInputElement>('input[name="pantry-location"]')!, name)
  app.root.querySelector<HTMLButtonElement>('[data-pantry-add-location]')!.click()
}

function choose(app: App, food: string, state: string) {
  const radios = [...row(app, food)!.querySelectorAll<HTMLElement>('[role="radio"]')]
  radios.find((radio) => text(radio.closest('label')) === state)!.click()
}

async function manage() {
  document.body.querySelector<HTMLButtonElement>('[data-pantry-manage]')!.click()
  await vi.waitFor(() => expect(dialog()).not.toBeNull())
}

beforeEach(async () => {
  pantry = { locations: [freezer([peas()]), cupboard()], version: 3 }
  nextLocation = 3
  nextStock = 2
  sent = {}
  localStorage.clear()
  await clearOffline()
  resetHubs()
})

afterEach(() => {
  mounted?.unmount()
  mounted = null
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  useLiveStore().disconnect()
})

describe('the pantry page', () => {
  it('asks a household with no locations to add one', async () => {
    pantry = { locations: [], version: 0 }
    const app = await open()

    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-no-locations]')).not.toBeNull())
    expect(text(app.root.querySelector('h1'))).toBe('Pantry')
    expect(app.root.querySelector('[data-pantry-location]')).toBeNull()
    expect(text(app.root.querySelector('[data-pantry-add-location]'))).toBe('Add a location')
  })

  it('adds a location, then a food in it as Have', async () => {
    pantry = { locations: [], version: 0 }
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-no-locations]')).not.toBeNull())

    await addLocation(app, ' Freezer ')

    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-location]')).not.toBeNull())
    expect(sent.addLocation).toEqual({ name: ' Freezer ' })
    expect(app.root.querySelector('[data-pantry-no-locations]')).toBeNull()
    const section = app.root.querySelector<HTMLElement>('[data-pantry-location]')!
    expect(text(section.querySelector('h2'))).toBe('Freezer')
    expect(section.querySelector('[data-pantry-empty]')).not.toBeNull()

    type(section.querySelector<HTMLInputElement>('input[type="search"]')!, 'pea')
    await vi.waitFor(() => expect(section.querySelector('[data-pantry-food-result]')).not.toBeNull(), { timeout: 2000 })
    section.querySelector<HTMLButtonElement>('[data-pantry-food-result][data-food-id="peas"] [data-pantry-add-food]')!.click()

    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    expect(sent.stock).toEqual({ foodId: 'peas', state: 'Have' })
    expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Have')
    expect(section.contains(row(app, 'peas'))).toBe(true)
    expect(section.querySelector('[data-pantry-empty]')).toBeNull()
  })

  it('shows each location with its foods in the household order', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

    const sections = [...app.root.querySelectorAll('[data-pantry-location]')]
    expect(sections.map((s) => text(s.querySelector('h2')))).toEqual(['Freezer', 'Cupboard'])
    expect(sections.map((s) => s.getAttribute('data-location-id'))).toEqual([lid(1), lid(2)])
    expect(sections[1]!.querySelector('[data-pantry-empty]')).not.toBeNull()
    expect(text(row(app, 'peas'))).toContain('Peas')
  })

  it('changes a food to Low in one tap', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    expect(row(app, 'peas')!.querySelector('[role="radiogroup"]')?.getAttribute('aria-label')).toBe('State of Peas')

    choose(app, 'peas', 'Low')

    await vi.waitFor(() => expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Low'))
    expect(sent.state).toEqual({ state: 'Low' })
    expect(app.requests.filter((r) => r.method === 'PUT')).toHaveLength(1)
  })

  it('sets an amount, shows it, and clears it', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

    row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-amount-edit]')!.click()
    await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('input[name="pantry-amount"]')).not.toBeNull())
    type(row(app, 'peas')!.querySelector<HTMLInputElement>('input[name="pantry-amount"]')!, '1.5')
    const unit = row(app, 'peas')!.querySelector<HTMLSelectElement>('select')!
    unit.value = 'kg'
    unit.dispatchEvent(new Event('change', { bubbles: true }))
    row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-amount-save]')!.click()

    await vi.waitFor(() => expect(text(row(app, 'peas')!.querySelector('[data-pantry-amount]'))).toBe('1.5 kg'))
    expect(sent.amount).toEqual({ amount: { quantity: { numerator: 3, denominator: 2 }, unit: 'kg' } })

    row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-amount-edit]')!.click()
    await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('[data-pantry-amount-clear]')).not.toBeNull())
    row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-amount-clear]')!.click()

    await vi.waitFor(() => expect(sent.amount).toEqual({ amount: null }))
    await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('[data-pantry-amount]')).toBeNull())
  })

  it('says why an amount that is not a number was not sent', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

    row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-amount-edit]')!.click()
    await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('input[name="pantry-amount"]')).not.toBeNull())
    type(row(app, 'peas')!.querySelector<HTMLInputElement>('input[name="pantry-amount"]')!, 'lots')
    row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-amount-save]')!.click()

    await vi.waitFor(() => expect(row(app, 'peas')!.querySelector('[data-pantry-amount-problem]')).not.toBeNull())
    expect(sent.amount).toBeUndefined()
  })

  it('removes a food', async () => {
    const app = await open({
      [`DELETE ${pantryPath}/stock/${sid(1)}`]: () => {
        location(lid(1)).stock = []
        return bump()
      },
    })
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

    row(app, 'peas')!.querySelector<HTMLButtonElement>('[data-pantry-remove]')!.click()

    await vi.waitFor(() => expect(row(app, 'peas')).toBeNull())
  })

  it('asks before it removes a location that holds foods, and says they go too', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await manage()

    dialog()!.querySelector<HTMLButtonElement>(`[data-pantry-location-row][data-location-id="${lid(1)}"] [data-pantry-location-remove]`)!.click()

    await vi.waitFor(() => expect(text(dialog())).toContain('Remove Freezer and the 1 food in it?'))
    expect(sent.removedLocation).toBeUndefined()
    dialog()!.querySelector<HTMLButtonElement>('[data-pantry-location-remove-confirm]')!.click()

    await vi.waitFor(() => expect(sent.removedLocation).toBe(lid(1)))
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(1))
    expect(row(app, 'peas')).toBeNull()
  })

  it('removes an empty location at once', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await manage()

    dialog()!.querySelector<HTMLButtonElement>(`[data-pantry-location-row][data-location-id="${lid(2)}"] [data-pantry-location-remove]`)!.click()

    await vi.waitFor(() => expect(sent.removedLocation).toBe(lid(2)))
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(1))
    expect(text(dialog())).not.toContain('Remove Cupboard and')
  })

  it('sends the whole order when a location moves down', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await manage()
    const rows = () => [...dialog()!.querySelectorAll('[data-pantry-location-row]')]
    expect(rows()[0]!.querySelector<HTMLButtonElement>('[data-pantry-location-up]')!.disabled).toBe(true)
    expect(rows()[1]!.querySelector<HTMLButtonElement>('[data-pantry-location-down]')!.disabled).toBe(true)

    rows()[0]!.querySelector<HTMLButtonElement>('[data-pantry-location-down]')!.click()

    await vi.waitFor(() => expect(sent.order).toEqual({ locationIds: [lid(2), lid(1)] }))
    await vi.waitFor(() =>
      expect([...app.root.querySelectorAll('[data-pantry-location]')].map((s) => s.getAttribute('data-location-id'))).toEqual([lid(2), lid(1)]),
    )
  })

  it('renames a location', async () => {
    const app = await open({
      [`PUT ${pantryPath}/locations/${lid(2)}`]: async (request) => {
        sent.rename = await request.json()
        location(lid(2)).name = (sent.rename as { name: string }).name
        return bump()
      },
    })
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await manage()

    const line = dialog()!.querySelector<HTMLElement>(`[data-pantry-location-row][data-location-id="${lid(2)}"]`)!
    line.querySelector<HTMLButtonElement>('[data-pantry-location-rename]')!.click()
    await vi.waitFor(() => expect(line.querySelector('input[name="pantry-location-name"]')).not.toBeNull())
    type(line.querySelector<HTMLInputElement>('input[name="pantry-location-name"]')!, 'Pantry shelf')
    line.querySelector<HTMLButtonElement>('[data-pantry-location-rename-save]')!.click()

    await vi.waitFor(() => expect(sent.rename).toEqual({ name: 'Pantry shelf' }))
    await vi.waitFor(() =>
      expect(text(app.root.querySelector(`[data-pantry-location][data-location-id="${lid(2)}"] h2`))).toBe('Pantry shelf'),
    )
  })

  it('says in a sentence when a location name is taken', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

    await addLocation(app, 'freezer')

    await vi.waitFor(() => expect(text(app.root.querySelector('[data-pantry-problem]'))).toContain('A location with that name already exists.'))
    expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(2)
  })

  it('says it could not load, and tries again', async () => {
    let failing = true
    const app = await open({
      [`GET ${pantryPath}`]: () => (failing ? problem(500, 'internal', 'Something went wrong. Try again.') : Response.json(pantry)),
    })

    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-failed]')).not.toBeNull())
    failing = false
    app.button('Try again').click()

    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    expect(app.root.querySelector('[data-pantry-failed]')).toBeNull()
  })

  it('says it needs a connection when offline and never asks the server', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open()

    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-offline]')).not.toBeNull())
    expect(text(app.root.querySelector('[data-pantry-offline]'))).toBe('The pantry needs a connection.')
    expect(app.requests.some((r) => r.url.endsWith('/pantry'))).toBe(false)
  })

  describe('while others change it', () => {
    async function connected() {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
      useLiveStore().connect(() => Promise.resolve(householdId))
      await vi.waitFor(() => expect(useLiveStore().live).toBe(true))
      await new Promise((done) => setTimeout(done, 50))
      return { app, hub: hubs[0]!, before: reads(app) }
    }

    it('reads again once for a notice of a newer version, and not for one it already holds', async () => {
      const { app, hub, before } = await connected()
      pantry = { locations: [freezer([peas(), { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Low' }]), cupboard()], version: 4 }

      hub.emit({ entity: 'pantry', version: 4 })

      await vi.waitFor(() => expect(row(app, 'flour')).not.toBeNull())
      expect(reads(app)).toBe(before + 1)

      hub.emit({ entity: 'pantry', version: 4 })
      hub.emit({ entity: 'pantry', version: 2 })
      await new Promise((done) => setTimeout(done, 50))
      expect(reads(app)).toBe(before + 1)
    })

    it('does not read again for the echo of its own change', async () => {
      const { app, hub, before } = await connected()

      choose(app, 'peas', 'Out')
      await vi.waitFor(() => expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Out'))
      hub.emit({ entity: 'pantry', version: Number(pantry.version) })
      await new Promise((done) => setTimeout(done, 50))

      expect(reads(app)).toBe(before)
    })

    it('says changes from others may be late when the connection is down, and Refresh reads again', async () => {
      const { app, before } = await connected()
      pantry = { locations: [freezer(), cupboard()], version: 9 }

      useLiveStore().late = true

      await vi.waitFor(() => expect(text(app.root.querySelector('[data-pantry-live-down]'))).toContain('Changes from others may be late.'))
      app.root.querySelector<HTMLButtonElement>('[data-pantry-refresh]')!.click()
      await vi.waitFor(() => expect(row(app, 'peas')).toBeNull())
      expect(reads(app)).toBe(before + 1)
    })
  })
})
