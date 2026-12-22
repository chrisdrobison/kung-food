import type { HouseholdSummary } from '@/api'

/**
 * Picks the household to work in: one not in `seen` (someone just joined it), else the chosen one, else the first. A suspended one only
 * when all are.
 */
export function chooseHousehold(list: HouseholdSummary[], chosen: string | null, seen: string[] | null): HouseholdSummary {
  const open = list.filter((h) => !h.suspended)
  const from = open.length > 0 ? open : list
  if (seen === null) return from.find((h) => h.id === chosen) ?? from.find((h) => h.role === 'Member') ?? from[0]!
  return from.find((h) => !seen.includes(h.id)) ?? from.find((h) => h.id === chosen) ?? from[0]!
}
