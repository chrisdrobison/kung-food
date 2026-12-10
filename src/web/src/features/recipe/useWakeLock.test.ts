import { defineComponent, h } from 'vue'
import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { useWakeLock, type WakeLockSource } from './useWakeLock'

function fakeWakeLock() {
  const sentinels: { released: boolean; release: () => Promise<void> }[] = []
  const source: WakeLockSource = {
    request: vi.fn(async () => {
      const sentinel = {
        released: false,
        release: async () => {
          sentinel.released = true
        },
      }
      sentinels.push(sentinel)
      return sentinel as never
    }),
  }
  return { source, sentinels, held: () => sentinels.filter((s) => !s.released).length }
}

const setVisibility = (state: 'visible' | 'hidden') => {
  Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => state })
  document.dispatchEvent(new Event('visibilitychange'))
}

const mountWith = (source: WakeLockSource | undefined) =>
  mount(defineComponent({ setup: () => (useWakeLock(() => source), () => h('div')) }))

afterEach(() => setVisibility('visible'))

describe('useWakeLock', () => {
  it('requests a screen wake lock when the page opens', async () => {
    const { source, held } = fakeWakeLock()
    mountWith(source)
    await flushPromises()
    expect(source.request).toHaveBeenCalledWith('screen')
    expect(held()).toBe(1)
  })

  it('asks again when the page becomes visible after the browser let the lock go', async () => {
    const { source, sentinels, held } = fakeWakeLock()
    mountWith(source)
    await flushPromises()
    sentinels[0]!.released = true
    setVisibility('hidden')
    setVisibility('visible')
    await flushPromises()
    expect(source.request).toHaveBeenCalledTimes(2)
    expect(held()).toBe(1)
  })

  it('does not ask twice while the lock is still held', async () => {
    const { source } = fakeWakeLock()
    mountWith(source)
    await flushPromises()
    setVisibility('visible')
    await flushPromises()
    expect(source.request).toHaveBeenCalledTimes(1)
  })

  it('releases the lock and stops listening when the page closes', async () => {
    const { source, held } = fakeWakeLock()
    const wrapper = mountWith(source)
    await flushPromises()
    wrapper.unmount()
    await flushPromises()
    expect(held()).toBe(0)
    setVisibility('visible')
    await flushPromises()
    expect(source.request).toHaveBeenCalledTimes(1)
  })

  it('releases a lock that is granted after the page has already closed', async () => {
    const { source, held } = fakeWakeLock()
    const wrapper = mountWith(source)
    wrapper.unmount()
    await flushPromises()
    expect(held()).toBe(0)
  })

  it('does nothing where the browser has no wake lock', async () => {
    const wrapper = mountWith(undefined)
    await flushPromises()
    setVisibility('visible')
    expect(() => wrapper.unmount()).not.toThrow()
  })

  it('says it is unavailable where there is no wake lock or the request is refused, and not when it is held', async () => {
    const report = async (source: WakeLockSource | undefined) => {
      let unavailable = false
      const wrapper = mount(
        defineComponent({
          setup() {
            const lock = useWakeLock(() => source)
            return () => (unavailable = lock.unavailable.value, h('div'))
          },
        }),
      )
      await flushPromises()
      wrapper.unmount()
      return unavailable
    }
    expect(await report(undefined)).toBe(true)
    expect(await report({ request: vi.fn(async () => Promise.reject(new DOMException('no', 'NotAllowedError'))) })).toBe(true)
    expect(await report(fakeWakeLock().source)).toBe(false)
  })

  it('carries on quietly when the browser refuses the request', async () => {
    const source: WakeLockSource = {
      request: vi.fn(async () => Promise.reject(new DOMException('no', 'NotAllowedError'))),
    }
    const wrapper = mountWith(source)
    await flushPromises()
    expect(() => wrapper.unmount()).not.toThrow()
  })
})
