import { defineStore } from 'pinia'
import { ref, watch } from 'vue'
import { ApiProblem, listHouseholds } from '@/api'
import { offlineEpoch, readOffline, writeOffline } from '@/features/offline/offlineStore'
import { useSessionStore } from '@/features/session/useSessionStore'

const cacheKey = 'household'

/** The household the app works in: the first one the account belongs to. */
export const useHouseholdStore = defineStore('household', () => {
  const session = useSessionStore()
  const householdId = ref<string | null>(null)

  watch(
    () => session.account?.id,
    (next, previous) => {
      if (previous && next !== previous) householdId.value = null
    },
  )

  async function resolve(): Promise<string> {
    if (householdId.value) return householdId.value
    const since = offlineEpoch()
    let households
    try {
      households = (await listHouseholds()).data
    } catch (error) {
      if (error instanceof ApiProblem && error.status < 500) throw error
      const saved = await readOffline<string>(cacheKey)
      if (!saved) throw error
      householdId.value = saved
      return saved
    }
    const first = households[0]
    if (!first) throw new Error('This account belongs to no household.')
    householdId.value = first.id
    await writeOffline(cacheKey, first.id, since)
    return first.id
  }

  /** The household without asking the server: the one held, or the one kept on the device. Null when neither is known. */
  async function known(): Promise<string | null> {
    return householdId.value ?? (await readOffline<string>(cacheKey)) ?? null
  }

  return { householdId, resolve, known }
})
