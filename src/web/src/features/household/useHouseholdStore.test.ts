import 'fake-indexeddb/auto'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, listEaters, type HouseholdDetail } from '@/api'
import { clearOffline, readOffline } from '@/features/offline/offlineStore'
import { onHouseholdChanged } from './householdChange'
import { useHouseholdStore } from './useHouseholdStore'

const makeSummary = (id: string, name: string, role: 'Owner' | 'Member', suspended = false): HouseholdDetail => ({ id, name, role, members: [], suspended })
const own = makeSummary('00000000-0000-4000-8000-00000000000a', 'Casey household', 'Owner')
const joined = makeSummary('00000000-0000-4000-8000-00000000000b', 'Alex household', 'Member')

let listed: HouseholdDetail[]
let started: HouseholdDetail[]
let calls: string[]
let reachable: boolean
let suspendedAnswer = false

/** Opens the app afresh with a new Pinia, keeping only what the device kept. */
function open() {
  setActivePinia(createPinia())
  return useHouseholdStore()
}

beforeEach(async () => {
  listed = [own]
  started = []
  calls = []
  reachable = true
  suspendedAnswer = false
  api.setConfig({
    baseUrl: 'http://localhost',
    fetch: (async (request: Request) => {
      calls.push(`${request.method} ${new URL(request.url).pathname}`)
      if (!reachable) throw new TypeError('Failed to fetch')
      if (suspendedAnswer)
        return Response.json(
          { type: 'urn:kungfood:problem:household-suspended', title: "This household is suspended by the server's admin.", status: 403 },
          { status: 403, headers: { 'Content-Type': 'application/problem+json' } },
        )
      return Response.json(request.method === 'POST' ? started : listed)
    }) as unknown as typeof fetch,
  })
  await clearOffline()
})

afterEach(() => vi.restoreAllMocks())

describe('the household the app works in', () => {
  it('is the only one of a member of one household', async () => {
    const store = open()

    expect(await store.resolve()).toBe(own.id)
    expect(store.households).toHaveLength(1)
  })

  it('asks the server to start an empty household when the account has none, and works in it', async () => {
    listed = []
    started = [own]
    const store = open()

    expect(await store.resolve()).toBe(own.id)
    expect(calls).toEqual(['GET /api/households', 'POST /api/households'])
    expect(store.households).toEqual([own])
  })

  it('does not ask for a new household while the account has one', async () => {
    await open().resolve()

    expect(calls).toEqual(['GET /api/households'])
  })

  it('prefers a household the account joined to one it owns when the device has chosen nothing', async () => {
    listed = [own, joined]

    expect(await open().resolve()).toBe(joined.id)
  })

  it('is the household just joined, for a device that had settled on its own', async () => {
    await open().resolve()
    listed = [own, joined]

    expect(await open().resolve()).toBe(joined.id)
  })

  it('moves to a household joined while the app is open when the households are read again', async () => {
    const store = open()
    await store.resolve()
    const changed = vi.fn()
    onHouseholdChanged(changed)
    listed = [own, joined]

    await store.refresh()

    expect(store.householdId).toBe(joined.id)
    expect(changed).toHaveBeenCalledOnce()
  })

  it('is the chosen one when the app is opened again', async () => {
    listed = [own, joined]
    const first = open()
    await first.resolve()
    await first.choose(own.id)

    const again = open()

    expect(await again.resolve()).toBe(own.id)
    expect(await readOffline<string>('household')).toBe(own.id)
  })

  it('keeps the chosen household after the list is read again, with nothing new in it', async () => {
    listed = [own, joined]
    const store = open()
    await store.resolve()
    await store.choose(own.id)

    await store.refresh()

    expect(store.householdId).toBe(own.id)
  })

  it('falls back to one the account is in when the chosen one is gone', async () => {
    listed = [own, joined]
    const first = open()
    await first.resolve()
    await first.choose(joined.id)
    listed = [own]

    const again = open()

    expect(await again.resolve()).toBe(own.id)
    expect(await readOffline<string>('household')).toBe(own.id)
  })

  it('announces a change only when the household in use is another', async () => {
    listed = [own, joined]
    const store = open()
    await store.resolve()
    const changed = vi.fn()
    onHouseholdChanged(changed)

    await store.choose(store.householdId!)
    await store.choose('00000000-0000-4000-8000-0000000000ff')
    expect(changed).not.toHaveBeenCalled()

    await store.choose(own.id === store.householdId ? joined.id : own.id)
    expect(changed).toHaveBeenCalledOnce()
  })

  it('is the chosen one without asking the server when it cannot be reached', async () => {
    listed = [own, joined]
    const first = open()
    await first.resolve()
    await first.choose(own.id)
    reachable = false

    expect(await open().resolve()).toBe(own.id)
  })

  it('is suspended when the only household is, and is not when the account has another', async () => {
    listed = [makeSummary(own.id, own.name, 'Owner', true)]
    const only = open()
    await only.resolve()

    expect(only.suspended).toBe(true)

    listed = [makeSummary(own.id, own.name, 'Owner', true), joined]
    const other = open()

    expect(await other.resolve()).toBe(joined.id)
    expect(other.suspended).toBe(false)
  })

  it('moves to another household when the API answers household-suspended for the open one', async () => {
    listed = [own, joined]
    const store = open()
    await store.resolve()
    await store.choose(own.id)
    listed = [makeSummary(own.id, own.name, 'Owner', true), joined]
    suspendedAnswer = true
    const changed = vi.fn()
    onHouseholdChanged(changed)

    await listEaters({ path: { householdId: own.id } }).catch(() => undefined)
    suspendedAnswer = false

    await vi.waitFor(() => expect(changed).toHaveBeenCalled())
    expect(store.householdId).toBe(joined.id)
  })
})
