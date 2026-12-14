import { reactive, ref } from 'vue'
import type { HouseholdSummary } from '@/api'
import { failureOf } from '@/features/recipe/recipeSource'
import { useHouseholdStore } from './useHouseholdStore'
import { loadHouseholds } from './householdSource'

/** The household the account page shows: its name and the signed-in account's role in it. */
export function useHousehold() {
  const household = ref<HouseholdSummary | null>(null)
  const households = ref<HouseholdSummary[]>([])
  const failure = ref<string | null>(null)

  async function load() {
    try {
      const loaded = await loadHouseholds()
      household.value = loaded.current
      households.value = loaded.households
      failure.value = null
    } catch (error) {
      failure.value = failureOf(error).message
    }
  }

  const put = (saved: HouseholdSummary) => {
    household.value = saved
    households.value = households.value.map((h) => (h.id === saved.id ? saved : h))
  }

  /** Moves to another household and shows it. */
  async function choose(id: string) {
    await useHouseholdStore().choose(id)
    household.value = households.value.find((h) => h.id === id) ?? household.value
    await load()
  }

  return reactive({ household, households, failure, load, put, choose })
}

export type HouseholdView = ReturnType<typeof useHousehold>
