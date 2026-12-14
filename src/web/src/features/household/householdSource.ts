import { listHouseholds, renameHousehold, type HouseholdSummary } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export async function loadHousehold(): Promise<HouseholdSummary> {
  const householdId = await useHouseholdStore().resolve()
  const found = (await listHouseholds()).data.find((h) => h.id === householdId)
  if (!found) throw new Error('This account belongs to no household.')
  return found
}

export async function renameCurrentHousehold(name: string): Promise<HouseholdSummary> {
  const householdId = await useHouseholdStore().resolve()
  return (await renameHousehold({ path: { householdId }, body: { name } })).data
}
