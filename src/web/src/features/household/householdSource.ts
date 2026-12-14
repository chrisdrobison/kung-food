import { renameHousehold, type HouseholdSummary } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

/** Every household the account belongs to, and the one the app works in. */
export async function loadHouseholds(): Promise<{ households: HouseholdSummary[]; current: HouseholdSummary }> {
  const store = useHouseholdStore()
  const households = await store.refresh()
  const current = households.find((h) => h.id === store.householdId)
  if (!current) throw new Error('This account belongs to no household.')
  return { households, current }
}

export async function renameCurrentHousehold(name: string): Promise<HouseholdSummary> {
  const householdId = await useHouseholdStore().resolve()
  return (await renameHousehold({ path: { householdId }, body: { name } })).data
}
