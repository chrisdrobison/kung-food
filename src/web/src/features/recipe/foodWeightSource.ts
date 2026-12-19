import { removeHouseholdFoodWeight, setHouseholdFoodWeight } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

/** Keeps what one of a measure of a food weighs for the household; `grams` is the decimal the member typed. */
export async function saveFoodWeight(foodId: string, measure: string, preparation: string | null, grams: string) {
  const householdId = await useHouseholdStore().resolve()
  await setHouseholdFoodWeight({ path: { householdId, foodId }, body: { measure, preparation, grams } })
}

/** Takes the household's weight back, so USDA's applies again. */
export async function removeFoodWeight(foodId: string, measure: string, preparation: string | null) {
  const householdId = await useHouseholdStore().resolve()
  await removeHouseholdFoodWeight({ path: { householdId, foodId }, query: { measure, ...(preparation ? { preparation } : {}) } })
}
