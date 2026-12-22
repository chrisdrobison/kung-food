import { listWords } from './tags'

export interface ListStatus {
  /** The search text, trimmed; empty when there is none. */
  term: string
  /** The labels of the tags the list is filtered by. */
  tags: readonly string[]
  count: number
  /** The name of the cookbook the list is filtered by, when it is. */
  cookbook?: string
}

const pluraliseRecipe = (count: number) => (count === 1 ? 'recipe' : 'recipes')

/** What the list says it is showing when it is a search, a tag filter, a cookbook, or any of them together. */
export function formatListStatus({ term, tags, count, cookbook }: ListStatus): string {
  const narrowed = [tags.length > 0 ? `tagged ${listWords(tags)}` : '', cookbook === undefined ? '' : `in the cookbook ${cookbook}`]
    .filter(Boolean)
    .join(' ')
  if (term) {
    const match = count === 0 ? 'No recipes match' : `${count} ${count === 1 ? 'recipe matches' : 'recipes match'}`
    return `${match} "${term}"${narrowed ? ` ${narrowed}` : ''}.`
  }
  return count === 0 ? `No recipes ${narrowed}.` : `${count} ${pluraliseRecipe(count)} ${narrowed}.`
}
