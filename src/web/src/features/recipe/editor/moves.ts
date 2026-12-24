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
  into: G | null
  moved: number
}

export type Delta = -1 | 1

interface Kind<G, T> {
  items: (group: G) => T[]
  isBlank: (item: T) => boolean
}

export function moveItem<G, T>(kind: Kind<G, T>, groups: G[], item: T, to: G, index: number): ItemPlacement<G> | null {
  const from = groups.find((group) => kind.items(group).includes(item))
  if (!from || !groups.includes(to)) return null
  const source = kind.items(from)
  source.splice(source.indexOf(item), 1)
  const target = kind.items(to)
  const at = Math.max(0, Math.min(index, target.length))
  target.splice(at, 0, item)
  return { group: to, index: at, count: target.length }
}

export function stepItem<G, T>(kind: Kind<G, T>, groups: G[], item: T, delta: Delta): ItemPlacement<G> | null {
  const group = groups.find((g) => kind.items(g).includes(item))
  if (!group) return null
  const at = kind.items(group).indexOf(item)
  if (delta < 0) {
    if (at > 0) return moveItem(kind, groups, item, group, at - 1)
    const previous = groups[groups.indexOf(group) - 1]
    return previous ? moveItem(kind, groups, item, previous, kind.items(previous).length) : null
  }
  if (at < kind.items(group).length - 1) return moveItem(kind, groups, item, group, at + 1)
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

/** The group's items go to the end of the group above; the first group has none above, so nothing happens. */
export function joinGroupAbove<G, T>(kind: Kind<G, T>, groups: G[], group: G): Removal<G> | null {
  const at = groups.indexOf(group)
  if (at < 1) return null
  const into = groups[at - 1]!
  const moving = kind.items(group)
  kind.items(into).push(...moving)
  groups.splice(at, 1)
  return { into, moved: moving.filter((item) => !kind.isBlank(item)).length }
}
