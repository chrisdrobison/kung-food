export interface ItemPlacement<G> {
  group: G
  index: number
  count: number
}

export interface GroupPlacement {
  index: number
  count: number
}

export interface Removal<G> {
  into: G
  moved: number
}

export type Delta = -1 | 1

interface Kind<G, T> {
  items: (group: G) => T[]
  isBlank: (item: T) => boolean
}

/** The places a row can move to in a group: all but the blank last row. */
const findPlacesIn = <G, T>(kind: Kind<G, T>, group: G) => {
  const items = kind.items(group)
  return items.length > 0 && kind.isBlank(items[items.length - 1]!) ? items.length - 1 : items.length
}

export const isTrailingBlank = <G, T>(kind: Kind<G, T>, group: G, item: T) => {
  const items = kind.items(group)
  return items[items.length - 1] === item && kind.isBlank(item)
}

export function moveItem<G, T>(kind: Kind<G, T>, groups: G[], item: T, to: G, index: number): ItemPlacement<G> | null {
  const from = groups.find((group) => kind.items(group).includes(item))
  if (!from || !groups.includes(to) || isTrailingBlank(kind, from, item)) return null
  const source = kind.items(from)
  source.splice(source.indexOf(item), 1)
  const target = kind.items(to)
  const at = Math.max(0, Math.min(index, findPlacesIn(kind, to)))
  target.splice(at, 0, item)
  return { group: to, index: at, count: findPlacesIn(kind, to) }
}

export function stepItem<G, T>(kind: Kind<G, T>, groups: G[], item: T, delta: Delta): ItemPlacement<G> | null {
  const group = groups.find((g) => kind.items(g).includes(item))
  if (!group || isTrailingBlank(kind, group, item)) return null
  const at = kind.items(group).indexOf(item)
  if (delta < 0) {
    if (at > 0) return moveItem(kind, groups, item, group, at - 1)
    const previous = groups[groups.indexOf(group) - 1]
    return previous ? moveItem(kind, groups, item, previous, findPlacesIn(kind, previous)) : null
  }
  if (at < findPlacesIn(kind, group) - 1) return moveItem(kind, groups, item, group, at + 1)
  const next = groups[groups.indexOf(group) + 1]
  return next ? moveItem(kind, groups, item, next, 0) : null
}

export function moveGroup<G>(groups: G[], group: G, index: number): GroupPlacement | null {
  const from = groups.indexOf(group)
  if (from < 0) return null
  const at = Math.max(0, Math.min(index, groups.length - 1))
  groups.splice(from, 1)
  groups.splice(at, 0, group)
  return { index: at, count: groups.length }
}

export function stepGroup<G>(groups: G[], group: G, delta: Delta): GroupPlacement | null {
  const at = groups.indexOf(group) + delta
  return at < 0 || at >= groups.length ? null : moveGroup(groups, group, at)
}

/** The group's filled rows go to the end of the previous group, or the start of the next one when it is first. */
export function removeGroup<G, T>(kind: Kind<G, T>, groups: G[], group: G): Removal<G> | null {
  const at = groups.indexOf(group)
  if (at < 0 || groups.length < 2) return null
  const into = groups[at === 0 ? 1 : at - 1]!
  const moving = kind.items(group).filter((item) => !kind.isBlank(item))
  const target = kind.items(into)
  target.splice(at === 0 ? 0 : findPlacesIn(kind, into), 0, ...moving)
  groups.splice(at, 1)
  return { into, moved: moving.length }
}
