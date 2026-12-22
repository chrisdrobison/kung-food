import type { RecipeDetail, RecipeListItem } from '@/api'
import { hasEveryTag, buildTagKey } from './tags'

/** Lower case with accents taken off, so "Jalapeño" and "jalapeno" are the same word. */
export const foldAccentsAndCase = (text: string) =>
  text
    .normalize('NFD')
    .replace(/\p{M}/gu, '')
    .toLowerCase()

/** Searches kept recipes by title, tag and ingredient, ignoring case and accents, in that order of match. Tags filter first. */
export function searchKept(list: RecipeListItem[], details: RecipeDetail[], text: string, tags: readonly string[] = []): RecipeListItem[] {
  const keys = tags.map(buildTagKey)
  const inScope = keys.length === 0 ? list : list.filter((item) => hasEveryTag(item.tags, keys))
  const wanted = foldAccentsAndCase(text.trim())
  if (!wanted) return keys.length === 0 ? [] : inScope.map((item) => ({ ...item, match: null }))
  const kept = new Map(details.map((d) => [d.id, d]))
  const byTitle: RecipeListItem[] = []
  const byTag: RecipeListItem[] = []
  const byLine: RecipeListItem[] = []
  for (const item of inScope) {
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
