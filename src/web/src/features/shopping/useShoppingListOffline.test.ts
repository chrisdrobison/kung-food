import 'fake-indexeddb/auto'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ShoppingItemDetail, ShoppingListDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { readCopy, readQueue } from './shoppingDevice'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))
vi.mock('@/features/household/useHouseholdStore', () => ({ useHouseholdStore: () => ({ known: async () => 'h1', resolve: async () => 'h1' }) }))
// A mocked module is kept when the modules are reset, so its error class is the one its own checks know.
vi.mock('./shoppingSource', async (importOriginal) => ({
  ...(await importOriginal<typeof import('./shoppingSource')>()),
  ApiProblem: (await import('@/api')).ApiProblem,
  loadShoppingList: vi.fn(),
  setChecked: vi.fn(),
  removeItem: vi.fn(),
  addByHand: vi.fn(),
}))

const item = (id: string, text: string, checked = false): ShoppingItemDetail => ({
  id,
  text,
  checked,
  amount: { parts: [], estimate: false },
  contributions: [{ id: `${id}-c`, lineText: text, scale: { numerator: 1, denominator: 1 } }],
})
const lemon = item('lemon', 'Lemon')
const flour = item('flour', 'Flour')
const listAt = (version: number, ...items: ShoppingItemDetail[]): ShoppingListDetail => ({ aisles: [{ items }], version })
const texts = (shown: ShoppingListDetail | null) =>
  (shown?.aisles ?? []).flatMap((aisle) => aisle.items.map((held) => `${held.text}${held.checked ? '*' : ''}`))

const unreachable = () => new TypeError('Failed to fetch')
const refusal = async (status: number, type = 'urn:kungfood:problem:shopping-text-invalid', detail = 'Refused.') => {
  const { ApiProblem } = (await import('./shoppingSource')) as unknown as { ApiProblem: typeof import('@/api').ApiProblem }
  return new ApiProblem(status, { type, title: 'x', status, detail } as never)
}
const gone = () => refusal(404, 'urn:kungfood:problem:no-such-shopping-item')

const setOnline = (online: boolean) => vi.stubGlobal('navigator', { ...navigator, onLine: online })

// A fresh copy of the modules is the app opened again: what the device kept is the only thing that carries over.
async function open() {
  vi.resetModules()
  setActivePinia(createPinia())
  const source = await import('./shoppingSource')
  const { useShoppingList } = await import('./useShoppingList')
  const { clearOffline: signOut } = await import('@/features/offline/offlineStore')
  for (const fn of [source.loadShoppingList, source.setChecked, source.removeItem, source.addByHand]) vi.mocked(fn).mockReset()
  return { shopping: useShoppingList(), source: vi.mocked(source), signOut }
}

async function opened(items: ShoppingItemDetail[] = [lemon, flour]) {
  setOnline(true)
  const app = await open()
  app.source.loadShoppingList.mockResolvedValue(listAt(1, ...items))
  await app.shopping.load()
  return app
}

const stops: Array<() => void> = []
const flush = async () => {
  for (let turn = 0; turn < 20; turn++) await Promise.resolve()
}

const letWritesLand = () => new Promise((done) => setTimeout(done, 40))

beforeEach(async () => {
  await letWritesLand()
  await clearOffline()
})

afterEach(async () => {
  vi.useRealTimers()
  stops.splice(0).forEach((stop) => stop())
  await letWritesLand()
  vi.unstubAllGlobals()
})

describe('the copy of the list kept on the device', () => {
  it('is saved after a read, with its version and the time, and shown when the app opens offline', async () => {
    await opened()
    await vi.waitFor(async () => expect((await readCopy('h1'))?.list.version).toBe(1))
    expect((await readCopy('h1'))?.syncedAt).toMatch(/^\d{4}-\d\d-\d\dT/)

    setOnline(false)
    const { shopping, source } = await open()
    await shopping.load()

    expect(texts(shopping.list.value)).toEqual(['Lemon', 'Flour'])
    expect(shopping.status.value).toBe('ready')
    expect(shopping.fromDevice.value).toBe(true)
    expect(shopping.syncedAt.value).not.toBeNull()
    expect(source.loadShoppingList).not.toHaveBeenCalled()
  })

  it('is shown when the server cannot be reached, though the browser says it is online', async () => {
    await opened()
    await vi.waitFor(async () => expect(await readCopy('h1')).toBeDefined())

    const { shopping, source } = await open()
    source.loadShoppingList.mockRejectedValue(unreachable())
    await shopping.load()

    expect(texts(shopping.list.value)).toEqual(['Lemon', 'Flour'])
    expect(shopping.status.value).toBe('ready')
    expect(shopping.fromDevice.value).toBe(true)
  })

  it('has nothing to show when the list was never read on this device', async () => {
    setOnline(false)
    const { shopping } = await open()

    await shopping.load()

    expect(shopping.list.value).toBeNull()
    expect(shopping.status.value).toBe('idle')
  })

  it('is replaced by what the server says once the queue is sent', async () => {
    const { shopping, source } = await opened()
    stops.push(shopping.follow())
    setOnline(false)
    await shopping.setChecked('lemon', true)
    setOnline(true)
    source.setChecked.mockResolvedValue(listAt(2))
    source.loadShoppingList.mockResolvedValue(listAt(5, item('lemon', 'Lemon', true), flour))

    window.dispatchEvent(new Event('online'))
    await vi.waitFor(async () => expect((await readCopy('h1'))?.list.version).toBe(5))
  })
})

describe('changes made offline', () => {
  it('show at once and wait in a queue kept on the device', async () => {
    const { shopping } = await opened()
    setOnline(false)

    expect(await shopping.setChecked('lemon', true)).toBe(true)
    expect(await shopping.addByHand('limes')).toBe(true)
    expect(await shopping.removeItem('flour')).toBe(true)

    expect(texts(shopping.list.value)).toEqual(['Lemon*', 'limes'])
    expect(shopping.waiting.value).toBe(3)
    await vi.waitFor(async () => expect((await readQueue('h1'))?.map((entry) => entry.kind)).toEqual(['check', 'add', 'delete']))
  })

  it('still show and still wait when the app is closed and opened again offline', async () => {
    const { shopping } = await opened()
    setOnline(false)
    await shopping.setChecked('lemon', true)
    await shopping.addByHand('limes')
    await vi.waitFor(async () => expect(await readQueue('h1')).toHaveLength(2))

    const again = await open()
    await again.shopping.load()

    expect(texts(again.shopping.list.value)).toEqual(['Lemon*', 'Flour', 'limes'])
    expect(again.shopping.waiting.value).toBe(2)
    expect(again.source.loadShoppingList).not.toHaveBeenCalled()
  })

  it('cancel each other when an item is added and then deleted before it was sent', async () => {
    const { shopping, source } = await opened()
    setOnline(false)
    await shopping.addByHand('limes')
    const added = shopping.list.value!.aisles[0]!.items.find((held) => held.text === 'limes')!

    await shopping.removeItem(added.id)

    expect(shopping.waiting.value).toBe(0)
    expect(texts(shopping.list.value)).toEqual(['Lemon', 'Flour'])
    setOnline(true)
    window.dispatchEvent(new Event('online'))
    await flush()
    expect(source.addByHand).not.toHaveBeenCalled()
  })

  it('are queued when a request cannot reach the server although the browser says it is online', async () => {
    const { shopping, source } = await opened()
    source.setChecked.mockRejectedValue(unreachable())

    expect(await shopping.setChecked('lemon', true)).toBe(true)

    expect(texts(shopping.list.value)).toEqual(['Lemon*', 'Flour'])
    expect(shopping.waiting.value).toBe(1)
    expect(shopping.problem.value).toBeNull()
  })

  it('are queued when the server itself fails', async () => {
    const { shopping, source } = await opened()
    source.removeItem.mockRejectedValue(await refusal(503))

    await shopping.removeItem('lemon')

    expect(shopping.waiting.value).toBe(1)
  })

  it('are not queued when the server refuses them, and the list goes back', async () => {
    const { shopping, source } = await opened()
    source.addByHand.mockRejectedValue(await refusal(400, undefined, 'Too long.'))

    expect(await shopping.addByHand('limes')).toBe(false)

    expect(texts(shopping.list.value)).toEqual(['Lemon', 'Flour'])
    expect(shopping.waiting.value).toBe(0)
    expect(shopping.problem.value).toBe('Too long.')
  })

  it('are treated as done online when the item is already gone', async () => {
    const { shopping, source } = await opened()
    source.setChecked.mockRejectedValue(await gone())
    source.loadShoppingList.mockResolvedValue(listAt(2, flour))

    expect(await shopping.setChecked('lemon', true)).toBe(true)

    await vi.waitFor(() => expect(texts(shopping.list.value)).toEqual(['Flour']))
    expect(shopping.problem.value).toBeNull()
  })

  it('wait behind the queue when something is already waiting, so the order holds', async () => {
    const { shopping, source } = await opened()
    source.setChecked.mockRejectedValue(unreachable())
    await shopping.setChecked('lemon', true)

    await shopping.removeItem('lemon')

    expect(source.removeItem).not.toHaveBeenCalled()
    expect(shopping.waiting.value).toBeGreaterThan(0)
  })
})

describe('sending the queue when the connection returns', () => {
  async function waitingChanges() {
    const app = await opened()
    stops.push(app.shopping.follow())
    setOnline(false)
    await app.shopping.setChecked('lemon', true)
    await app.shopping.addByHand('limes')
    await app.shopping.removeItem('flour')
    const added = vi.mocked(app.source.addByHand)
    app.source.setChecked.mockResolvedValue(listAt(2))
    app.source.removeItem.mockResolvedValue(listAt(2))
    added.mockResolvedValue(listAt(2))
    app.source.loadShoppingList.mockClear()
    app.source.loadShoppingList.mockResolvedValue(listAt(9, item('lemon', 'Lemon', true), item('lime', 'Limes')))
    return app
  }

  it('sends the changes in the order they were made, one at a time, then reads the list once and replaces what it holds', async () => {
    const { shopping, source } = await waitingChanges()
    const order: string[] = []
    let running = 0
    let most = 0
    const track = (name: string) => async () => {
      order.push(name)
      most = Math.max(most, ++running)
      await Promise.resolve()
      running -= 1
      return listAt(2)
    }
    source.setChecked.mockImplementation(track('check'))
    source.addByHand.mockImplementation(track('add'))
    source.removeItem.mockImplementation(track('delete'))

    setOnline(true)
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(shopping.waiting.value).toBe(0))
    await vi.waitFor(() => expect(shopping.list.value?.version).toBe(9))

    expect(order).toEqual(['check', 'add', 'delete'])
    expect(most).toBe(1)
    expect(source.loadShoppingList).toHaveBeenCalledTimes(1)
    expect(texts(shopping.list.value)).toEqual(['Lemon*', 'Limes'])
    expect(shopping.sent.value).toBe(true)
    await vi.waitFor(async () => expect(await readQueue('h1')).toEqual([]))
  })

  it('sends the id made on the device with an added item', async () => {
    const { shopping, source } = await waitingChanges()
    const added = shopping.list.value!.aisles[0]!.items.find((held) => held.text === 'limes')!

    setOnline(true)
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(source.addByHand).toHaveBeenCalledWith('limes', added.id))
  })

  it('sends it again when the live connection is made again', async () => {
    const { shopping, source } = await waitingChanges()
    const { useLiveStore } = await import('@/features/live/useLiveStore')
    const stop = shopping.follow()
    const live = useLiveStore()
    live.connect(() => Promise.resolve('h1'))
    setOnline(true)
    await vi.waitFor(() => expect(shopping.waiting.value).toBe(0))

    expect(source.setChecked).toHaveBeenCalledTimes(1)
    stop()
  })

  it('sends what waited when the page opens online', async () => {
    const { shopping } = await waitingChanges()
    await vi.waitFor(async () => expect(await readQueue('h1')).toHaveLength(3))
    const again = await open()
    again.source.setChecked.mockResolvedValue(listAt(2))
    again.source.removeItem.mockResolvedValue(listAt(2))
    again.source.addByHand.mockResolvedValue(listAt(2))
    again.source.loadShoppingList.mockResolvedValue(listAt(9, flour))
    setOnline(true)

    await again.shopping.load()

    expect(again.source.setChecked).toHaveBeenCalledTimes(1)
    expect(again.source.addByHand).toHaveBeenCalledTimes(1)
    expect(again.shopping.waiting.value).toBe(0)
    expect(texts(again.shopping.list.value)).toEqual(['Flour'])
    expect(shopping).toBeDefined()
  })

  it('counts an item that is already gone as sent and says nothing', async () => {
    const { shopping, source } = await waitingChanges()
    source.setChecked.mockRejectedValue(await gone())
    source.removeItem.mockRejectedValue(await gone())

    setOnline(true)
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(shopping.waiting.value).toBe(0))

    expect(source.addByHand).toHaveBeenCalledTimes(1)
    expect(shopping.dropped.value).toEqual([])
  })

  it('stops when the server cannot be reached and keeps the rest', async () => {
    const { shopping, source } = await waitingChanges()
    source.setChecked.mockResolvedValue(listAt(2))
    source.addByHand.mockRejectedValue(unreachable())

    setOnline(true)
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(shopping.waiting.value).toBe(2))
    await flush()

    expect(source.removeItem).not.toHaveBeenCalled()
    expect(source.loadShoppingList).not.toHaveBeenCalled()
    expect(shopping.sent.value).toBe(false)
    await vi.waitFor(async () => expect((await readQueue('h1'))?.map((entry) => entry.kind)).toEqual(['add', 'delete']))
  })

  it('sends again when the connection returns while a send that is about to fail is still running', async () => {
    const { shopping, source } = await waitingChanges()
    const pending = Promise.withResolvers<ShoppingListDetail>()
    source.setChecked.mockImplementationOnce(() => pending.promise)

    setOnline(true)
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(source.setChecked).toHaveBeenCalledTimes(1))
    window.dispatchEvent(new Event('online'))
    pending.reject(unreachable())

    await vi.waitFor(() => expect(shopping.waiting.value).toBe(0))
    expect(source.setChecked).toHaveBeenCalledTimes(2)
  })

  it('drops a change the server refuses, names it, and still sends the rest', async () => {
    const { shopping, source } = await waitingChanges()
    source.addByHand.mockRejectedValue(await refusal(400, undefined, 'An item is at most 1000 characters.'))

    setOnline(true)
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(shopping.waiting.value).toBe(0))

    expect(shopping.dropped.value).toEqual([{ label: 'Adding "limes"', reason: 'An item is at most 1000 characters.' }])
    expect(source.removeItem).toHaveBeenCalledTimes(1)
    await vi.waitFor(() => expect(shopping.list.value?.version).toBe(9))
    shopping.forgetDropped()
    expect(shopping.dropped.value).toEqual([])
  })

  it('puts the waiting changes back over a list read while they are waiting', async () => {
    const { shopping, source } = await opened()
    source.setChecked.mockRejectedValue(unreachable())
    await shopping.setChecked('lemon', true)
    source.loadShoppingList.mockResolvedValue(listAt(3, lemon, flour))

    await shopping.refresh()

    expect(shopping.list.value?.version).toBe(3)
    expect(texts(shopping.list.value)).toEqual(['Lemon*', 'Flour'])
  })

  it('does not read again for the notices its own changes make, nor take an older list back', async () => {
    const { shopping, source } = await waitingChanges()
    const { useLiveStore } = await import('@/features/live/useLiveStore')
    const stop = shopping.follow()
    const live = useLiveStore()
    live.connect(() => Promise.resolve('h1'))
    await vi.waitFor(() => expect(live.live).toBe(true))
    await flush()
    source.loadShoppingList.mockClear()
    const { hubs } = (await import('@/features/live/liveHub')) as unknown as typeof import('@/test/liveHubFake')
    const hub = hubs.at(-1)!
    let version = 1
    const answer = (name: 'setChecked' | 'addByHand' | 'removeItem') =>
      source[name].mockImplementation(async () => {
        version += 1
        hub.emit({ entity: 'shopping-list', version })
        return listAt(version)
      })
    answer('setChecked')
    answer('addByHand')
    answer('removeItem')

    setOnline(true)
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(shopping.waiting.value).toBe(0))
    await vi.waitFor(() => expect(shopping.list.value?.version).toBe(9))
    await flush()

    expect(source.loadShoppingList).toHaveBeenCalledTimes(1)
    stop()
  })

  it('says briefly that the changes were sent', async () => {
    const { shopping } = await waitingChanges()
    setOnline(true)
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })

    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(shopping.sent.value).toBe(true))
    vi.advanceTimersByTime(10_000)

    expect(shopping.sent.value).toBe(false)
  })
})

describe('signing out', () => {
  it('leaves the device with no list and no waiting changes, here or in the store', async () => {
    const { shopping, signOut } = await opened()
    setOnline(false)
    await shopping.setChecked('lemon', true)
    await vi.waitFor(async () => expect(await readQueue('h1')).toHaveLength(1))

    await signOut()

    expect(await readCopy('h1')).toBeUndefined()
    expect(await readQueue('h1')).toBeUndefined()
    expect(shopping.list.value).toBeNull()
    expect(shopping.waiting.value).toBe(0)
  })

  it('does not write what an answer that comes after signing out brings', async () => {
    const { shopping, source, signOut } = await opened()
    let answer: (list: ShoppingListDetail) => void = () => undefined
    source.setChecked.mockReturnValue(new Promise((resolve) => (answer = resolve)))
    const changed = shopping.setChecked('lemon', true)
    await flush()

    await signOut()
    answer(listAt(2, item('lemon', 'Lemon', true), flour))
    await changed
    await flush()

    expect(await readCopy('h1')).toBeUndefined()
    expect(shopping.list.value).toBeNull()
  })
})
