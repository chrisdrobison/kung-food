import { afterAll, afterEach } from 'vitest'

class ResizeObserverStub {
  observe() {}
  unobserve() {}
  disconnect() {}
}

globalThis.ResizeObserver ??= ResizeObserverStub

class IntersectionObserverStub {
  observe() {}
  unobserve() {}
  disconnect() {}
  takeRecords() {
    return []
  }
}

globalThis.IntersectionObserver ??= IntersectionObserverStub as unknown as typeof IntersectionObserver

window.matchMedia ??= ((query: string) => ({
  matches: false,
  media: query,
  onchange: null,
  addEventListener() {},
  removeEventListener() {},
  addListener() {},
  removeListener() {},
  dispatchEvent: () => false,
})) as typeof window.matchMedia

Element.prototype.scrollIntoView ??= () => {}
Element.prototype.hasPointerCapture ??= () => false
Element.prototype.setPointerCapture ??= () => {}
Element.prototype.releasePointerCapture ??= () => {}

afterEach(() => {
  document.body.innerHTML = ''
})

// Node's intervals outlive the test page, so one left by a mounted app would run with no document.
const startInterval = globalThis.setInterval
const intervals: ReturnType<typeof setInterval>[] = []
globalThis.setInterval = ((...args: Parameters<typeof setInterval>) => {
  const interval = startInterval(...args)
  intervals.push(interval)
  return interval
}) as typeof setInterval

afterAll(() => intervals.forEach((interval) => clearInterval(interval)))
