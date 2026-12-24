import type { ImportDuplicateDetail } from '@/api'

export interface DuplicateLine {
  lead: string
  items: { recipeId: string; title: string; to: string }[]
}

/**
 * The lines that tell the member about recipes they already have that a draft looks like: those saved from the same page
 * first, then those that only look alike. Empty when there are none.
 */
export function buildDuplicateNotice(duplicates: readonly ImportDuplicateDetail[] | undefined): DuplicateLine[] {
  const listUnder = (lead: string, same: boolean) => ({
    lead,
    items: (duplicates ?? [])
      .filter((d) => (d.reason === 'SameSource') === same)
      .map((d) => ({ recipeId: d.recipeId, title: d.title, to: `/recipes/${d.recipeId}` })),
  })
  return [listUnder('You already have this page:', true), listUnder('You may already have it:', false)].filter((line) => line.items.length > 0)
}
