export const ENTRIES_SHOWN = 5

export interface CountedName {
  name: string
  count: number
}

const compareByName = (a: string, b: string) => a.localeCompare(b, undefined, { sensitivity: 'base' }) || (a < b ? -1 : a > b ? 1 : 0)

/** Most recipes first, ties by name. */
export const sortByMostUsed = <T extends CountedName>(entries: readonly T[]): T[] =>
  [...entries].sort((a, b) => b.count - a.count || compareByName(a.name, b.name))

/** The first five by that order, and after them the chosen ones that fall beyond. */
export function pickTopEntries<T extends CountedName>(entries: readonly T[], isChosen: (entry: T) => boolean, limit = ENTRIES_SHOWN): T[] {
  const ordered = sortByMostUsed(entries)
  return [...ordered.slice(0, limit), ...ordered.slice(limit).filter(isChosen)]
}

/** "dinner, 8 recipes": what a screen reader says for an entry. */
export const formatEntryName = (name: string, count: number) => `${name}, ${count} ${count === 1 ? 'recipe' : 'recipes'}`
