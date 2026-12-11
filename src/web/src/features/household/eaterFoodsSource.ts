import { listEaters, searchFoods, setEaterFoods, type EaterFoodRequest, type EaterSummary, type KnownFoodDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export const needsConnection = 'Changing the foods someone does not eat needs a connection.'

export async function loadEaters(): Promise<EaterSummary[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await listEaters({ path: { householdId } })).data
}

export async function findFoods(text: string, signal?: AbortSignal): Promise<KnownFoodDetail[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await searchFoods({ path: { householdId }, query: { q: text }, signal })).data
}

export async function saveEaterFoods(eaterId: string, foods: EaterFoodRequest[]): Promise<EaterSummary> {
  const householdId = await useHouseholdStore().resolve()
  return (await setEaterFoods({ path: { householdId, eaterId }, body: { foods } })).data
}
