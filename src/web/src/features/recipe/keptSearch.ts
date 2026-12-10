import type { RecipeDetail, RecipeListItem } from '@/api'
import { hasEveryTag, tagKey } from './tags'

/** Lower case with accents taken off, so "Jalapeño" and "jalapeno" are the same word. */
export const fold = (text: string) =>
  text
    .normalize('NFD')
    .replace(/\p{M}/gu, '')
    .toLowerCase()

/**
 * Searches the recipes kept on the device by title, tag and ingredient lines: a case- and accent-insensitive substring, no typo
 * tolerance. Title matches come first, then tags, then ingredients, each in the order of the list. A recipe whose detail was never
 * opened here can only match by its title or its listed tags. With tags to filter by, only recipes holding all of them are searched;
 * with no text the filtered list comes back as it is.
 */
export function searchKept(list: RecipeListItem[], details: RecipeDetail[], text: string, tags: readonly string[] = []): RecipeListItem[] {
  const keys = tags.map(tagKey)
  const inScope = keys.length === 0 ? list : list.filter((item) => hasEveryTag(item.tags, keys))
  const wanted = fold(text.trim())
  if (!wanted) return keys.length === 0 ? [] : inScope.map((item) => ({ ...item, match: null }))
  const kept = new Map(details.map((d) => [d.id, d]))
  const byTitle: RecipeListItem[] = []
  const byTag: RecipeListItem[] = []
  const byLine: RecipeListItem[] = []
  for (const item of inScope) {
    if (fold(item.title).includes(wanted)) {
      byTitle.push({ ...item, match: null })
      continue
    }
    const tag = (item.tags ?? []).find((label) => fold(label).includes(wanted))
    if (tag) {
      byTag.push({ ...item, match: { kind: 'Tag', text: tag } })
      continue
    }
    const line = kept
      .get(item.id)
      ?.ingredientGroups.flatMap((g) => g.lines)
      .find((l) => fold(l.text).includes(wanted))
    if (line) byLine.push({ ...item, match: { kind: 'Ingredient', text: line.text } })
  }
  return [...byTitle, ...byTag, ...byLine]
}
