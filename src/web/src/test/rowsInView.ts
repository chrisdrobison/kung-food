import { vi } from 'vitest'

/** Stands in for the browser's IntersectionObserver, so a test says which rows are near the view. */
export function stubRowsInView() {
  const observers = new Set<{ rows: Set<Element>; report: (entries: IntersectionObserverEntry[]) => void }>()

  vi.stubGlobal(
    'IntersectionObserver',
    class {
      private readonly entry: { rows: Set<Element>; report: (entries: IntersectionObserverEntry[]) => void }
      constructor(callback: IntersectionObserverCallback) {
        this.entry = { rows: new Set(), report: (entries) => callback(entries, this as unknown as IntersectionObserver) }
        observers.add(this.entry)
      }
      observe(row: Element) {
        this.entry.rows.add(row)
      }
      unobserve(row: Element) {
        this.entry.rows.delete(row)
      }
      disconnect() {
        observers.delete(this.entry)
      }
    },
  )

  return {
    /** Scrolls so that only the rows the test picks are near. */
    showOnly(isNear: (row: Element) => boolean) {
      for (const { rows, report } of [...observers])
        report([...rows].map((row) => ({ target: row, isIntersecting: isNear(row), boundingClientRect: row.getBoundingClientRect() }) as IntersectionObserverEntry))
    },
  }
}
