import type { RecipeDetail, RecipeListItem } from '@/api'

/** Lower case with accents taken off, so "Jalapeño" and "jalapeno" are the same word. */
export const foldAccentsAndCase = (text: string) =>
  text
    .normalize('NFD')
    .replace(/\p{M}/gu, '')
    .toLowerCase()

/** Searches kept recipes by title, tag and ingredient, ignoring case and accents, in that order of match. */
export function searchKept(list: RecipeListItem[], details: RecipeDetail[], text: string): RecipeListItem[] {
  const wanted = foldAccentsAndCase(text.trim())
  if (!wanted) return []
  const kept = new Map(details.map((d) => [d.id, d]))
  const byTitle: RecipeListItem[] = []
  const byTag: RecipeListItem[] = []
  const byLine: RecipeListItem[] = []
  for (const item of list) {
    if (foldAccentsAndCase(item.title).includes(wanted)) {
      byTitle.push({ ...item, match: null })
      continue
    }
    const tag = (item.tags ?? []).find((label) => foldAccentsAndCase(label).includes(wanted))
    if (tag) {
      byTag.push({ ...item, match: { kind: 'Tag', text: tag } })
      continue
    }
    const line = kept
      .get(item.id)
      ?.ingredientGroups.flatMap((g) => g.lines)
      .find((l) => foldAccentsAndCase(l.text).includes(wanted))
    if (line) byLine.push({ ...item, match: { kind: 'Ingredient', text: line.text } })
  }
  return [...byTitle, ...byTag, ...byLine]
}
