export type Delta = -1 | 1

export interface Moved<T> {
  items: T[]
  /** Where the moved item is now, counting from 0. */
  index: number
}

/** The items with the one that has this id put at the index; null when it is not there or would not move. */
export function moveTo<T extends { id: string }>(items: readonly T[], id: string, index: number): Moved<T> | null {
  const from = items.findIndex((item) => item.id === id)
  if (from < 0) return null
  const to = Math.min(Math.max(index, 0), items.length - 1)
  if (to === from) return null
  const next = [...items]
  const [moved] = next.splice(from, 1)
  next.splice(to, 0, moved!)
  return { items: next, index: to }
}

/** The items with the one that has this id moved one place; null at the edge. */
export function stepBy<T extends { id: string }>(items: readonly T[], id: string, delta: Delta): Moved<T> | null {
  const from = items.findIndex((item) => item.id === id)
  const to = from + delta
  return from < 0 || to < 0 || to >= items.length ? null : moveTo(items, id, to)
}
