import { vi } from 'vitest'

// Lets a test decide how wide every element is, and tell ResizeObserver users when that changes.
export function stubContainerWidth(initialWidth: number) {
  let width = initialWidth
  const callbacks = new Set<ResizeObserverCallback>()

  vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(
    () => ({ width, height: 600, top: 0, left: 0, right: width, bottom: 600, x: 0, y: 0, toJSON: () => ({}) }) as DOMRect,
  )
  vi.stubGlobal(
    'ResizeObserver',
    class {
      constructor(callback: ResizeObserverCallback) {
        callbacks.add(callback)
      }
      observe() {}
      unobserve() {}
      disconnect() {}
    },
  )

  return {
    resize(next: number) {
      width = next
      callbacks.forEach((cb) => cb([{ contentRect: { width: next } } as ResizeObserverEntry], {} as ResizeObserver))
    },
  }
}
