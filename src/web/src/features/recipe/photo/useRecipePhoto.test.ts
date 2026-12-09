import { defineComponent, h } from 'vue'
import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipePhotoDetail } from '@/api'

vi.mock('@/features/household/useHouseholdStore', () => ({ useHouseholdStore: () => ({ resolve: async () => 'household-1' }) }))

const { useRecipePhoto } = await import('./useRecipePhoto')

const base: RecipePhotoDetail = { state: 'Processing', width: 100, height: 80, placeholder: null, version: 'v1', variants: [], failureReason: null }
const ready: RecipePhotoDetail = { ...base, state: 'Ready', variants: [{ edge: 320, width: 100, height: 80 }] }

function mountPhoto(initial: RecipePhotoDetail | null, deps: Parameters<typeof useRecipePhoto>[2]) {
  let api!: ReturnType<typeof useRecipePhoto>
  const wrapper = mount(
    defineComponent({
      setup() {
        api = useRecipePhoto('recipe-1', initial, { intervalMs: 1500, ...deps })
        return () => h('div')
      },
    }),
  )
  return { api, wrapper }
}

const hide = (hidden: boolean) => {
  Object.defineProperty(document, 'hidden', { value: hidden, configurable: true })
  document.dispatchEvent(new Event('visibilitychange'))
}

beforeEach(() => vi.useFakeTimers())
afterEach(() => {
  hide(false)
  vi.useRealTimers()
})

describe('reading a photo that is being prepared', () => {
  it('reads again every interval and stops once it is ready', async () => {
    const read = vi.fn().mockResolvedValueOnce(base).mockResolvedValueOnce(ready)
    const { api } = mountPhoto(base, { read })
    await flushPromises()

    await vi.advanceTimersByTimeAsync(1500)
    expect(read).toHaveBeenCalledTimes(1)
    await vi.advanceTimersByTimeAsync(1500)
    expect(read).toHaveBeenCalledTimes(2)
    expect(api.photo.value?.state).toBe('Ready')

    await vi.advanceTimersByTimeAsync(10_000)
    expect(read).toHaveBeenCalledTimes(2)
  })

  it('stops when the photo has failed', async () => {
    const read = vi.fn().mockResolvedValue({ ...base, state: 'Failed', failureReason: 'No.' })
    mountPhoto(base, { read })
    await flushPromises()

    await vi.advanceTimersByTimeAsync(1500)
    await vi.advanceTimersByTimeAsync(10_000)

    expect(read).toHaveBeenCalledTimes(1)
  })

  it('does not read a photo that is already settled', async () => {
    const read = vi.fn()
    mountPhoto(ready, { read })
    await flushPromises()

    await vi.advanceTimersByTimeAsync(10_000)

    expect(read).not.toHaveBeenCalled()
  })

  it('pauses while the page is hidden and carries on when it is shown', async () => {
    const read = vi.fn().mockResolvedValue(base)
    mountPhoto(base, { read })
    await flushPromises()

    hide(true)
    await vi.advanceTimersByTimeAsync(10_000)
    expect(read).not.toHaveBeenCalled()

    hide(false)
    await vi.advanceTimersByTimeAsync(1500)
    expect(read).toHaveBeenCalledTimes(1)
  })

  it('stops when the page is left', async () => {
    const read = vi.fn().mockResolvedValue(base)
    const { wrapper } = mountPhoto(base, { read })
    await flushPromises()

    wrapper.unmount()
    await vi.advanceTimersByTimeAsync(10_000)

    expect(read).not.toHaveBeenCalled()
  })

  it('stops quietly when the server cannot be reached', async () => {
    const read = vi.fn().mockRejectedValue(new TypeError('Failed to fetch'))
    mountPhoto(base, { read })
    await flushPromises()

    await vi.advanceTimersByTimeAsync(10_000)

    expect(read).toHaveBeenCalledTimes(1)
  })
})

describe('changing the photo', () => {
  it('starts reading after an add leaves it processing', async () => {
    const add = vi.fn().mockResolvedValue(base)
    const read = vi.fn().mockResolvedValue(ready)
    const { api } = mountPhoto(null, { add, read })
    await flushPromises()

    await api.choose(new File(['x'], 'a.jpg'))
    await vi.advanceTimersByTimeAsync(1500)

    expect(add).toHaveBeenCalledOnce()
    expect(api.photo.value?.state).toBe('Ready')
  })

  it('keeps the photo and says why when removing fails offline', async () => {
    const remove = vi.fn().mockRejectedValue(new TypeError('Failed to fetch'))
    const { api } = mountPhoto(ready, { remove })
    await flushPromises()

    expect(await api.discard()).toBe(false)

    expect(api.photo.value).toBe(ready)
    expect(api.problem.value).toContain('needs a connection')
  })
})
