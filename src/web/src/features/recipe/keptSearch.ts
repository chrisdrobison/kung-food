import type { RecipeDetail, RecipeListItem } from '@/api'

/** Lower case with accents taken off, so "Jalapeño" and "jalapeno" are the same word. */
export const fold = (text: string) =>
  text
    .normalize('NFD')
    .replace(/\p{M}/gu, '')
    .toLowerCase()

/**
 * Searches the recipes kept on the device by title and ingredient lines: a case- and accent-insensitive substring, no typo tolerance.
 * Title matches come first, then ingredient matches, each in the order of the list. A recipe whose detail was never opened here can
 * only match by its title.
 */
export function searchKept(list: RecipeListItem[], details: RecipeDetail[], text: string): RecipeListItem[] {
  const wanted = fold(text.trim())
  if (!wanted) return []
  const kept = new Map(details.map((d) => [d.id, d]))
  const byTitle: RecipeListItem[] = []
  const byLine: RecipeListItem[] = []
  for (const item of list) {
    if (fold(item.title).includes(wanted)) {
      byTitle.push({ ...item, match: null })
      continue
    }
    const line = kept
      .get(item.id)
      ?.ingredientGroups.flatMap((g) => g.lines)
      .find((l) => fold(l.text).includes(wanted))
    if (line) byLine.push({ ...item, match: { kind: 'Ingredient', text: line.text } })
  }
  return [...byTitle, ...byLine]
}
