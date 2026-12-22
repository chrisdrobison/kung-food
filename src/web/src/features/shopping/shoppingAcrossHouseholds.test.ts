import 'fake-indexeddb/auto'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, type ShoppingItemDetail, type ShoppingListDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { clearOffline } from '@/features/offline/offlineStore'
import { readCopy, readQueue } from './shoppingDevice'
import { useShoppingList } from './useShoppingList'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))

const ownId = '11111111-0000-4000-8000-00000000000a'
const joinedId = '11111111-0000-4000-8000-00000000000b'
const households = [ownId, joinedId].map((id) => ({ id, name: id, role: 'Owner', members: [] }))

const makeItem = (id: string, text: string, checked = false): ShoppingItemDetail => ({
  id,
  text,
  checked,
  amount: { parts: [], estimate: false },
  contributions: [{ id: `${id}-c`, lineText: text, scale: { numerator: 1, denominator: 1 } }],
})
const makeListOf = (...items: ShoppingItemDetail[]): ShoppingListDetail => ({ aisles: [{ items }], version: 1 })
let lists: Record<string, ShoppingListDetail>
const texts = (shown: ShoppingListDetail | null) => (shown?.aisles ?? []).flatMap((a) => a.items.map((i) => `${i.text}${i.checked ? '*' : ''}`))

let reachable: boolean
let sent: string[]

beforeEach(async () => {
  reachable = true
  sent = []
  lists = { [ownId]: makeListOf(makeItem('lemon', 'Lemon')), [joinedId]: makeListOf(makeItem('flour', 'Flour')) }
  vi.stubGlobal('navigator', { ...navigator, onLine: true })
  api.setConfig({
    baseUrl: 'http://localhost',
    fetch: (async (input: Request) => {
      if (!reachable) throw new TypeError('Failed to fetch')
      const { pathname } = new URL(input.url)
      if (pathname === '/api/households') return Response.json(households)
      sent.push(`${input.method} ${pathname}`)
      const id = pathname.split('/')[3]!
      if (input.method === 'PUT') lists[id] = makeListOf(makeItem('lemon', 'Lemon', true))
      return Response.json(lists[id])
    }) as unknown as typeof fetch,
  })
  setActivePinia(createPinia())
  await clearOffline()
})

afterEach(() => vi.unstubAllGlobals())

const settleWrites = () => new Promise((done) => setTimeout(done, 40))

describe('the shopping list across households', () => {
  it('shows the chosen household and never the other one', async () => {
    const store = useHouseholdStore()
    const shopping = useShoppingList()
    await store.resolve()
    await store.choose(ownId)
    await shopping.load()
    expect(texts(shopping.list.value)).toEqual(['Lemon'])

    await store.choose(joinedId)
    expect(shopping.list.value).toBeNull()
    await shopping.load()

    expect(texts(shopping.list.value)).toEqual(['Flour'])
    await settleWrites()
    expect(texts((await readCopy(ownId))?.list ?? null)).toEqual(['Lemon'])
    expect(texts((await readCopy(joinedId))?.list ?? null)).toEqual(['Flour'])
  })

  it('keeps a change made offline for its household and sends it there, not to the household switched to', async () => {
    const store = useHouseholdStore()
    const shopping = useShoppingList()
    await store.resolve()
    await store.choose(ownId)
    await shopping.load()
    reachable = false
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    await shopping.setChecked('lemon', true)
    await settleWrites()
    expect((await readQueue(ownId))?.length).toBe(1)

    reachable = true
    sent = []
    vi.stubGlobal('navigator', { ...navigator, onLine: true })
    await store.choose(joinedId)
    await shopping.load()
    await settleWrites()

    expect(texts(shopping.list.value)).toEqual(['Flour'])
    expect(sent.some((request) => request.includes(ownId))).toBe(false)
    expect(await readQueue(joinedId)).toBeUndefined()
    expect((await readQueue(ownId))?.length).toBe(1)

    await store.choose(ownId)
    await shopping.load()
    await settleWrites()

    expect(sent).toContain(`PUT /api/households/${ownId}/shopping-list/items/lemon/checked`)
    expect(sent.some((request) => request.includes(joinedId) && request.startsWith('PUT'))).toBe(false)
    expect(texts(shopping.list.value)).toEqual(['Lemon*'])
  })
})
