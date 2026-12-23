import { vi } from 'vitest'

type Listener = (event: { matches: boolean }) => void

/** Makes window.matchMedia answer from a settable viewport width (px, 1rem = 16px). */
export function stubViewport(initialWidth: number, pointer?: 'fine' | 'coarse') {
  let width = initialWidth
  const queries = new Set<{ test: () => boolean; listeners: Set<Listener>; last: boolean }>()

  vi.stubGlobal('matchMedia', (query: string) => {
    const min = /min-width:\s*([\d.]+)(px|rem)/.exec(query)
    const limit = min ? Number(min[1]) * (min[2] === 'rem' ? 16 : 1) : 0
    const asksPointer = pointer !== undefined && query.includes('pointer:')
    const test = () => (asksPointer ? query.includes(`pointer: ${pointer}`) : width >= limit)
    const entry = { test, listeners: new Set<Listener>(), last: test() }
    queries.add(entry)
    return {
      media: query,
      get matches() {
        return entry.test()
      },
      addEventListener: (_: string, l: Listener) => entry.listeners.add(l),
      removeEventListener: (_: string, l: Listener) => entry.listeners.delete(l),
    }
  })

  return {
    resize(next: number) {
      width = next
      for (const q of queries) {
        const now = q.test()
        if (now !== q.last) {
          q.last = now
          q.listeners.forEach((l) => l({ matches: now }))
        }
      }
    },
  }
}
