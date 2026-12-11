import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { hubs, outcome, resetHubs } from '@/test/liveHubFake'
import { lateAfterMs, useLiveStore } from './useLiveStore'

vi.mock('./liveHub', async () => await import('@/test/liveHubFake'))

const household = 'aaaaaaaa-0000-4000-8000-000000000001'
const resolve = () => Promise.resolve(household)

beforeEach(() => {
  vi.useFakeTimers()
  setActivePinia(createPinia())
  resetHubs()
})

afterEach(() => {
  vi.useRealTimers()
})

describe('the live connection', () => {
  it('connects to the household and tells listeners it is up', async () => {
    const live = useLiveStore()
    const connected = vi.fn()
    live.onConnected(connected)

    live.connect(resolve)
    await vi.advanceTimersByTimeAsync(0)

    expect(hubs).toHaveLength(1)
    expect(hubs[0]!.householdId).toBe(household)
    expect(live.live).toBe(true)
    expect(connected).toHaveBeenCalledTimes(1)
  })

  it('hands a notice only to those listening for that entity', async () => {
    const live = useLiveStore()
    const shopping = vi.fn()
    const other = vi.fn()
    live.onNotice('shopping-list', shopping)
    live.onNotice('recipe', other)
    live.connect(resolve)
    await vi.advanceTimersByTimeAsync(0)

    hubs[0]!.emit({ entity: 'shopping-list', version: 4 })

    expect(shopping).toHaveBeenCalledWith(4)
    expect(other).not.toHaveBeenCalled()
  })

  it('tells listeners again after the connection comes back', async () => {
    const live = useLiveStore()
    const connected = vi.fn()
    live.onConnected(connected)
    live.connect(resolve)
    await vi.advanceTimersByTimeAsync(0)

    hubs[0]!.drop()
    expect(live.live).toBe(false)
    hubs[0]!.recover()

    expect(live.live).toBe(true)
    expect(connected).toHaveBeenCalledTimes(2)
  })

  it('is late only after the connection has been down for a few seconds, and not late once it is back', async () => {
    const live = useLiveStore()
    live.connect(resolve)
    await vi.advanceTimersByTimeAsync(0)

    hubs[0]!.drop()
    await vi.advanceTimersByTimeAsync(lateAfterMs - 1)
    expect(live.late).toBe(false)
    await vi.advanceTimersByTimeAsync(2)
    expect(live.late).toBe(true)

    hubs[0]!.recover()
    expect(live.late).toBe(false)
  })

  it('keeps trying when the first connection fails, and is late meanwhile', async () => {
    const live = useLiveStore()
    outcome.failures = 3

    live.connect(resolve)
    await vi.advanceTimersByTimeAsync(0)
    expect(live.live).toBe(false)
    await vi.advanceTimersByTimeAsync(lateAfterMs + 1)
    expect(live.late).toBe(true)
    await vi.advanceTimersByTimeAsync(10000)

    expect(hubs.length).toBeGreaterThanOrEqual(4)
    expect(live.live).toBe(true)
    expect(live.late).toBe(false)
  })

  it('connects again when the hub gives up', async () => {
    const live = useLiveStore()
    live.connect(resolve)
    await vi.advanceTimersByTimeAsync(0)

    for (const closed of hubs[0]!.closeds) closed()
    await vi.advanceTimersByTimeAsync(0)

    expect(hubs).toHaveLength(2)
    expect(live.live).toBe(true)
  })

  it('closes the connection and does not try again when disconnected', async () => {
    const live = useLiveStore()
    live.connect(resolve)
    await vi.advanceTimersByTimeAsync(0)

    live.disconnect()
    await vi.advanceTimersByTimeAsync(lateAfterMs * 2)

    expect(hubs[0]!.stopped).toBe(true)
    expect(live.live).toBe(false)
    expect(live.late).toBe(false)
    expect(hubs).toHaveLength(1)
  })
})
