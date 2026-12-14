import { reactive, ref } from 'vue'
import type { HouseholdSummary } from '@/api'
import { failureOf } from '@/features/recipe/recipeSource'
import { loadHousehold } from './householdSource'

/** The household the account page shows: its name and the signed-in account's role in it. */
export function useHousehold() {
  const household = ref<HouseholdSummary | null>(null)
  const failure = ref<string | null>(null)

  async function load() {
    try {
      household.value = await loadHousehold()
      failure.value = null
    } catch (error) {
      failure.value = failureOf(error).message
    }
  }

  const put = (saved: HouseholdSummary) => {
    household.value = saved
  }

  return reactive({ household, failure, load, put })
}

export type HouseholdView = ReturnType<typeof useHousehold>
