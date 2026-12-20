import type { HouseholdSummary } from '@/api'

/**
 * The household to work in. `seen` is the ids the device has met before, or null when it has met none.
 * A household not seen before wins (someone just joined it); otherwise the chosen one; otherwise the first.
 * A suspended household is passed over for one that is not, and used only when every household is suspended.
 */
export function chooseHousehold(list: HouseholdSummary[], chosen: string | null, seen: string[] | null): HouseholdSummary {
  const open = list.filter((h) => !h.suspended)
  const from = open.length > 0 ? open : list
  if (seen === null) return from.find((h) => h.id === chosen) ?? from.find((h) => h.role === 'Member') ?? from[0]!
  return from.find((h) => !seen.includes(h.id)) ?? from.find((h) => h.id === chosen) ?? from[0]!
}
