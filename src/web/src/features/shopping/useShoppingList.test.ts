import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { ShoppingListDetail } from '@/api'
import { useLiveStore } from '@/features/live/useLiveStore'
import { hubs, resetHubs } from '@/test/liveHubFake'
import * as source from './shoppingSource'
import { useShoppingList } from './useShoppingList'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))
vi.mock('./shoppingSource', () => ({
  loadShoppingList: vi.fn(),
  setChecked: vi.fn(),
  getFailureMessage: (error: unknown) => String(error),
  mayRetry: () => false,
  isGone: () => false,
  needsConnection: '',
}))

const makeListAt = (version: number): ShoppingListDetail => ({ aisles: [], version })
const load = vi.mocked(source.loadShoppingList)

async function startFollowingList() {
  const shopping = useShoppingList()
  const stop = shopping.follow()
  await shopping.load()
  const live = useLiveStore()
  live.connect(() => Promise.resolve('household'))
  await vi.waitFor(() => expect(live.live).toBe(true))
  await vi.waitFor(() => expect(load).toHaveBeenCalledTimes(2))
  load.mockClear()
  return { shopping, hub: hubs[0]!, stop }
}

beforeEach(() => {
  setActivePinia(createPinia())
  resetHubs()
  load.mockReset()
  load.mockResolvedValue(makeListAt(1))
})

describe('following the shopping list', () => {
  it('reads the list again when a notice carries a higher version', async () => {
    const { shopping, hub } = await startFollowingList()
    load.mockResolvedValue(makeListAt(2))

    hub.emit({ entity: 'shopping-list', version: 2 })

    await vi.waitFor(() => expect(shopping.list.value?.version).toBe(2))
    expect(load).toHaveBeenCalledTimes(1)
  })

  it('ignores a notice for a version it already holds', async () => {
    const { shopping, hub } = await startFollowingList()

    hub.emit({ entity: 'shopping-list', version: 1 })
    hub.emit({ entity: 'shopping-list', version: 0 })
    await Promise.resolve()

    expect(load).not.toHaveBeenCalled()
    expect(shopping.list.value?.version).toBe(1)
  })

  it('ignores a notice about something else', async () => {
    const { hub } = await startFollowingList()

    hub.emit({ entity: 'recipe', version: 9 })
    await Promise.resolve()

    expect(load).not.toHaveBeenCalled()
  })

  it('does not read the list again for the notice of its own change, even when the notice comes first', async () => {
    const { shopping, hub } = await startFollowingList()
    let answer: (list: ShoppingListDetail) => void = () => {}
    vi.mocked(source.setChecked).mockReturnValue(new Promise((resolve) => (answer = resolve)))

    const changed = shopping.setChecked('item', true)
    hub.emit({ entity: 'shopping-list', version: 2 })
    answer(makeListAt(2))
    await changed
    await Promise.resolve()

    expect(shopping.list.value?.version).toBe(2)
    expect(load).not.toHaveBeenCalled()
  })

  it('does not read the list again for the notice of its own change that comes after the answer', async () => {
    const { shopping, hub } = await startFollowingList()
    vi.mocked(source.setChecked).mockResolvedValue(makeListAt(2))

    await shopping.setChecked('item', true)
    hub.emit({ entity: 'shopping-list', version: 2 })
    await Promise.resolve()

    expect(load).not.toHaveBeenCalled()
  })

  it('reads again after a change of its own when a notice says someone else changed it later still', async () => {
    const { shopping, hub } = await startFollowingList()
    let answer: (list: ShoppingListDetail) => void = () => {}
    vi.mocked(source.setChecked).mockReturnValue(new Promise((resolve) => (answer = resolve)))
    load.mockResolvedValue(makeListAt(3))

    const changed = shopping.setChecked('item', true)
    hub.emit({ entity: 'shopping-list', version: 3 })
    answer(makeListAt(2))
    await changed

    await vi.waitFor(() => expect(shopping.list.value?.version).toBe(3))
    expect(load).toHaveBeenCalledTimes(1)
  })

  it('reads the list again once for a burst of notices that arrive while it is reading', async () => {
    const { shopping, hub } = await startFollowingList()
    let answer: (list: ShoppingListDetail) => void = () => {}
    load.mockReturnValueOnce(new Promise((resolve) => (answer = resolve)))
    load.mockResolvedValue(makeListAt(4))

    hub.emit({ entity: 'shopping-list', version: 2 })
    hub.emit({ entity: 'shopping-list', version: 3 })
    hub.emit({ entity: 'shopping-list', version: 4 })
    answer(makeListAt(2))

    await vi.waitFor(() => expect(shopping.list.value?.version).toBe(4))
    expect(load).toHaveBeenCalledTimes(2)
  })

  it('reads the list again after the connection comes back, since a notice may have been missed', async () => {
    const { shopping, hub } = await startFollowingList()
    load.mockResolvedValue(makeListAt(5))

    hub.dropAndRecover()

    await vi.waitFor(() => expect(shopping.list.value?.version).toBe(5))
    expect(load).toHaveBeenCalledTimes(1)
  })

  it('stops reading for notices once it is told to stop following', async () => {
    const { hub, stop } = await startFollowingList()

    stop()
    hub.emit({ entity: 'shopping-list', version: 7 })
    hub.dropAndRecover()
    await Promise.resolve()

    expect(load).not.toHaveBeenCalled()
  })

  it('keeps what it holds when the read after a notice fails', async () => {
    const { shopping, hub } = await startFollowingList()
    load.mockRejectedValue(new Error('offline'))

    hub.emit({ entity: 'shopping-list', version: 2 })
    await Promise.resolve()
    await Promise.resolve()

    expect(shopping.list.value?.version).toBe(1)
  })
})

describe('the list followed and read from two places at once', () => {
  it('keeps the newer answer when an older read lands after it', async () => {
    const { shopping } = await startFollowingList()
    let answer: (list: ShoppingListDetail) => void = () => {}
    load.mockReturnValueOnce(new Promise((resolve) => (answer = resolve)))
    const opening = shopping.load()
    await vi.waitFor(() => expect(load).toHaveBeenCalledTimes(1))
    load.mockResolvedValue(makeListAt(3))

    await shopping.refresh()
    answer(makeListAt(2))
    await opening

    expect(shopping.list.value?.version).toBe(3)
  })

  it('goes on following for the one that stays when the other stops', async () => {
    const { shopping, hub, stop } = await startFollowingList()
    const stopOther = shopping.follow()
    load.mockResolvedValue(makeListAt(2))

    stop()
    hub.emit({ entity: 'shopping-list', version: 2 })

    await vi.waitFor(() => expect(shopping.list.value?.version).toBe(2))
    stopOther()
    hub.emit({ entity: 'shopping-list', version: 3 })
    await Promise.resolve()
    expect(load).toHaveBeenCalledTimes(1)
  })
})

describe('ticking an item', () => {
  const makeWithItem = (version: number, checked: boolean): ShoppingListDetail => ({
    version,
    aisles: [{ items: [{ id: 'item', text: 'Flour', checked, amount: { parts: [], estimate: false }, contributions: [] }] }],
  })
  const ticked = (shopping: ReturnType<typeof useShoppingList>) => shopping.list.value?.aisles[0]?.items[0]?.checked

  it('shows the tick before the server answers', async () => {
    load.mockResolvedValue(makeWithItem(1, false))
    const { shopping } = await startFollowingList()
    let answer: (list: ShoppingListDetail) => void = () => undefined
    vi.mocked(source.setChecked).mockReturnValue(new Promise((resolve) => (answer = resolve)))

    const changed = shopping.setChecked('item', true)

    expect(ticked(shopping)).toBe(true)
    answer(makeWithItem(2, true))
    expect(await changed).toBe(true)
    expect(shopping.list.value?.version).toBe(2)
  })

  it('takes the tick back when the server refuses', async () => {
    load.mockResolvedValue(makeWithItem(1, false))
    const { shopping } = await startFollowingList()
    vi.mocked(source.setChecked).mockRejectedValue(new Error('refused'))

    expect(await shopping.setChecked('item', true)).toBe(false)

    expect(ticked(shopping)).toBe(false)
    expect(shopping.problem.value).toContain('refused')
  })
})
