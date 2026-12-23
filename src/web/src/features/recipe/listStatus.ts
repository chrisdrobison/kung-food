export interface ListStatus {
  /** The search text, trimmed; empty when there is none. */
  term: string
  shown: number
  /** How many recipes the household has. */
  total: number
  /** Whether a filter is narrowing what would be shown without it. */
  filtered: boolean
}

export const formatRecipeCount = (shown: number, total: number) => `${shown} of ${total} ${total === 1 ? 'recipe' : 'recipes'}`

/** What the list says it is showing when it is a search, filtered, or both; empty otherwise. */
export function formatListStatus({ term, shown, total, filtered }: ListStatus): string {
  if (term) {
    if (shown === 0) return `No recipes match "${term}"${filtered ? ' with these filters' : ''}.`
    return `${shown} ${shown === 1 ? 'recipe matches' : 'recipes match'} "${term}".`
  }
  if (!filtered) return ''
  return shown === 0 ? 'No recipes match these filters.' : `${formatRecipeCount(shown, total)}.`
}
