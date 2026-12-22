import { defineStore } from 'pinia'
import { computed, ref, watch } from 'vue'
import { ApiProblem, listHouseholds, onHouseholdSuspended, startHouseholdIfNone, type HouseholdDetail } from '@/api'
import { getOfflineEpoch, readOffline, writeOffline } from '@/features/offline/offlineStore'
import { useSessionStore } from '@/features/session/useSessionStore'
import { announceHouseholdChanged } from './householdChange'
import { chooseHousehold } from './householdChoice'

const chosenKey = 'household'
const seenKey = 'households-seen'

/** The household the app works in: the one chosen on this device, kept apart from the others the account belongs to. */
export const useHouseholdStore = defineStore('household', () => {
  const session = useSessionStore()
  const householdId = ref<string | null>(null)
  const households = ref<HouseholdDetail[]>([])
  let offered: string | null = null
  let pending: Promise<string> | null = null

  /** Whether the household in use is suspended by the server's admin, as the last list of households said. */
  const suspended = computed(() => households.value.find((h) => h.id === householdId.value)?.suspended === true)

  // An answer of household-suspended for the open household means the list is out of date: read it again, which also moves to another household that is not suspended.
  onHouseholdSuspended(() => {
    if (householdId.value) void refresh().catch(() => undefined)
  })

  watch(
    () => session.account?.id,
    (next, previous) => {
      if (previous && next !== previous) {
        householdId.value = null
        households.value = []
        offered = null
      }
    },
  )

  /** Reads the account's households; the server makes a new one if the only one was deleted. */
  async function read(): Promise<HouseholdDetail[]> {
    const listed = (await listHouseholds()).data
    return listed.length > 0 ? listed : (await startHouseholdIfNone()).data
  }

  async function adoptHouseholdList(list: HouseholdDetail[], since: number) {
    if (list.length === 0) throw new Error('This account belongs to no household.')
    const [saved, seen] = await Promise.all([readOffline<string>(chosenKey), readOffline<string[]>(seenKey)])
    const before = householdId.value ?? offered
    const next = chooseHousehold(list, householdId.value ?? saved ?? null, seen ?? (saved ? [saved] : null))
    households.value = list
    householdId.value = next.id
    offered = next.id
    await writeOffline(chosenKey, next.id, since)
    await writeOffline(seenKey, list.map((h) => h.id), since)
    if (before && before !== next.id) announceHouseholdChanged()
  }

  /** Reads the account's households again and moves to another if the one in use is gone or a new one has joined. */
  async function refresh(): Promise<HouseholdDetail[]> {
    const since = getOfflineEpoch()
    await adoptHouseholdList(await read(), since)
    return households.value
  }

  async function start(): Promise<string> {
    const since = getOfflineEpoch()
    let list: HouseholdDetail[]
    try {
      list = await read()
    } catch (error) {
      if (error instanceof ApiProblem && error.status < 500) throw error
      const saved = await readOffline<string>(chosenKey)
      if (!saved) throw error
      householdId.value = saved
      return saved
    }
    await adoptHouseholdList(list, since)
    return householdId.value!
  }

  async function resolve(): Promise<string> {
    if (householdId.value) return householdId.value
    pending ??= start().finally(() => (pending = null))
    return pending
  }

  /** The household without asking the server: the one held, or the one kept on the device. Null when neither is known. */
  async function getKnownHouseholdId(): Promise<string | null> {
    const id = householdId.value ?? (await readOffline<string>(chosenKey)) ?? null
    offered ??= id
    return id
  }

  /** Works in another of the account's households, and keeps the choice on the device. */
  async function choose(id: string) {
    if (id === householdId.value || !households.value.some((h) => h.id === id)) return
    householdId.value = id
    offered = id
    announceHouseholdChanged()
    await writeOffline(chosenKey, id)
  }

  return { householdId, households, suspended, resolve, refresh, getKnownHouseholdId, choose }
})
