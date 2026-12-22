import { reactive, ref } from 'vue'
import type { HouseholdDetail } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import { useHouseholdStore } from './useHouseholdStore'
import { loadHouseholds } from './householdSource'

/** The household the account page shows: its name and the signed-in account's role in it. */
export function useAccountHousehold() {
  const household = ref<HouseholdDetail | null>(null)
  const households = ref<HouseholdDetail[]>([])
  const failure = ref<string | null>(null)

  async function load() {
    try {
      const loaded = await loadHouseholds()
      household.value = loaded.current
      households.value = loaded.households
      failure.value = null
    } catch (error) {
      failure.value = toFailure(error).message
    }
  }

  const put = (saved: HouseholdDetail) => {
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

export type HouseholdView = ReturnType<typeof useAccountHousehold>
