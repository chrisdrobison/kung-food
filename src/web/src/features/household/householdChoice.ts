import type { HouseholdSummary } from '@/api'

/**
 * The household to work in. `seen` is the ids the device has met before, or null when it has met none.
 * A household not seen before wins (someone just joined it); otherwise the chosen one; otherwise the first.
 */
export function chooseHousehold(list: HouseholdSummary[], chosen: string | null, seen: string[] | null): HouseholdSummary {
  if (seen === null) return list.find((h) => h.id === chosen) ?? list.find((h) => h.role === 'Member') ?? list[0]!
  return list.find((h) => !seen.includes(h.id)) ?? list.find((h) => h.id === chosen) ?? list[0]!
}
