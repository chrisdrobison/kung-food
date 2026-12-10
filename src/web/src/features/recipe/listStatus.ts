import { listWords } from './tags'

export interface ListStatus {
  /** The search text, trimmed; empty when there is none. */
  term: string
  /** The labels of the tags the list is filtered by. */
  tags: readonly string[]
  count: number
}

const recipes = (count: number) => (count === 1 ? 'recipe' : 'recipes')

/** What the list says it is showing when it is a search, a tag filter, or both. */
export function listStatus({ term, tags, count }: ListStatus): string {
  const tagged = tags.length > 0 ? `tagged ${listWords(tags)}` : ''
  if (term) {
    const match = count === 0 ? 'No recipes match' : `${count} ${count === 1 ? 'recipe matches' : 'recipes match'}`
    return `${match} "${term}"${tagged ? ` ${tagged}` : ''}.`
  }
  return count === 0 ? `No recipes ${tagged}.` : `${count} ${recipes(count)} ${tagged}.`
}
