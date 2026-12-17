import { countNewCookbookActivity, getCookbookActivity, markCookbookActivitySeen, type CookbookActivityEntryItem } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export type { CookbookActivityEntryItem }

// Activity is read from the server each time and kept nowhere on the device.

/** The new count of each cookbook that has activity to show, by cookbook id. */
export async function loadActivityCounts(): Promise<Record<string, number>> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await countNewCookbookActivity({ path: { householdId } })
  return Object.fromEntries(data.map((c) => [c.cookbookId, Number(c.newCount)]))
}

export async function loadActivity(cookbookId: string): Promise<CookbookActivityEntryItem[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await getCookbookActivity({ path: { householdId, cookbookId } })).data.entries
}

export async function markActivitySeen(cookbookId: string, through: string): Promise<void> {
  const householdId = await useHouseholdStore().resolve()
  await markCookbookActivitySeen({ path: { householdId, cookbookId }, body: { through } })
}
