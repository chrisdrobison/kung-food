import type { ImportDuplicateDetail } from '@/api'

export interface DuplicateNotice {
  title: string
  items: { recipeId: string; title: string; why: string; to: string }[]
  choices: string
}

const why = (reason: ImportDuplicateDetail['reason']) =>
  reason === 'SameSource' ? 'saved from the same page' : 'a similar title and the same kind of ingredients'

export const duplicateChoices =
  'Open one of them, keep reviewing and save this one anyway, or cancel. Nothing is saved until you press Save recipe.'

/** What to tell the member about the recipes they already have that a draft looks like; null when there are none. */
export function duplicateNoticeOf(duplicates: readonly ImportDuplicateDetail[] | undefined): DuplicateNotice | null {
  if (!duplicates || duplicates.length === 0) return null
  return {
    title: duplicates.some((d) => d.reason === 'SameSource')
      ? 'You already have this recipe from the same page'
      : 'This looks like a recipe you already have',
    items: duplicates.map((d) => ({ recipeId: d.recipeId, title: d.title, why: why(d.reason), to: `/recipes/${d.recipeId}` })),
    choices: duplicateChoices,
  }
}
