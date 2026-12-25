import { afterEach, describe, expect, it, vi } from 'vitest'
import type { RouteLocationNormalizedLoaded } from 'vue-router'
import { restoreScrollPosition } from './restoreScrollPosition'

const page = {} as RouteLocationNormalizedLoaded

/** Makes the page as tall as the test says; jsdom lays nothing out. */
function stubPageHeight(height: number) {
  vi.spyOn(document.documentElement, 'scrollHeight', 'get').mockReturnValue(height)
}

const restore = (top: number) => Promise.resolve(restoreScrollPosition(page, page, { left: 0, top }))

afterEach(() => {
  vi.restoreAllMocks()
  vi.useRealTimers()
})

describe('going back to a page', () => {
  it('waits until the page is tall enough, then goes to where it was left', async () => {
    stubPageHeight(500)
    const settled = vi.fn()
    const restored = restore(4000).then((position) => (settled(), position))
    await new Promise((resolve) => setTimeout(resolve, 60))
    expect(settled).not.toHaveBeenCalled()

    stubPageHeight(9000)

    expect(await restored).toEqual({ left: 0, top: 4000 })
  })

  it('leaves the page alone once the person scrolls it', async () => {
    stubPageHeight(500)
    const restored = restore(4000)
    window.dispatchEvent(new Event('wheel'))
    expect(await restored).toBe(false)
  })

  it('goes as far as it can when the page stays shorter', async () => {
    vi.useFakeTimers()
    stubPageHeight(500)
    const restored = restore(4000)
    await vi.advanceTimersByTimeAsync(10_000)
    expect(await restored).toEqual({ left: 0, top: 4000 })
  })
})

it('leaves the scroll position alone when a page is opened, not gone back to', async () => {
  expect(await restoreScrollPosition(page, page, null)).toBe(false)
})
