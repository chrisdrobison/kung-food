import { reactive, ref } from 'vue'
import type { HouseholdDetail } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import { useHouseholdStore } from './useHouseholdStore'
import { createKeyedQueue } from './createKeyedQueue'
import { loadHouseholds, makeHouseholdOwner, renameHouseholdById, stepDownInHousehold } from './householdSource'

/** The household the account page shows: its name and the signed-in account's role in it. */
export function useAccountHousehold() {
  const household = ref<HouseholdDetail | null>(null)
  const households = ref<HouseholdDetail[]>([])
  const failure = ref<string | null>(null)

  let turn = 0
  let reading = 0

  async function load() {
    const mine = ++turn
    reading++
    try {
      const loaded = await loadHouseholds()
      if (mine !== turn) return
      household.value = loaded.current
      households.value = loaded.households
      failure.value = null
    } catch (error) {
      if (mine === turn) failure.value = toFailure(error).message
    } finally {
      reading--
    }
  }

  /** Puts a saved household in place, reading again when an older read is on its way. */
  const put = (saved: HouseholdDetail) => {
    if (household.value?.id === saved.id) household.value = saved
    households.value = households.value.map((h) => (h.id === saved.id ? saved : h))
    if (reading) void load()
  }

  const queue = createKeyedQueue()

  /** Renames a household once the renames of it before this one are answered. */
  const rename = (id: string, name: string) => queue(id, async () => put(await renameHouseholdById(id, name)))

  const makeOwner = (id: string, accountId: string) => queue(id, async () => put(await makeHouseholdOwner(id, accountId)))

  const stepDown = (id: string) => queue(id, async () => put(await stepDownInHousehold(id)))

  /** Moves to another household and shows it. */
  async function choose(id: string) {
    await useHouseholdStore().choose(id)
    household.value = households.value.find((h) => h.id === id) ?? household.value
    await load()
  }

  return reactive({ household, households, failure, load, put, rename, makeOwner, stepDown, choose })
}

export type HouseholdView = ReturnType<typeof useAccountHousehold>
