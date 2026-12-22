import { defineStore } from 'pinia'
import { computed, shallowRef, watch } from 'vue'
import { onHouseholdChanged } from '@/features/household/householdChange'
import { useSessionStore } from '@/features/session/useSessionStore'
import { loadActivityCounts } from './cookbookActivitySource'

/** How many entries are new in each cookbook that has activity to show, shared by the nav, the tiles and the cookbook pages. Only the newest answer is kept. */
export const useCookbookActivity = defineStore('cookbookActivity', () => {
  const session = useSessionStore()
  const counts = shallowRef<Record<string, number>>({})
  const total = computed(() => Object.values(counts.value).reduce((sum, n) => sum + n, 0))
  let wanted = false
  let latest = 0
  let stops: Array<() => void> = []

  const has = (cookbookId: string) => cookbookId in counts.value
  const getCount = (cookbookId: string) => counts.value[cookbookId] ?? 0

  function drop() {
    latest++
    counts.value = {}
  }

  /** Reads again. A failed read says nothing and keeps what was there. */
  async function refresh() {
    if (!wanted) return
    const mine = ++latest
    try {
      const read = await loadActivityCounts()
      if (mine === latest) counts.value = read
    } catch {
      // Silent: the numbers are a hint, never a reason to show an error.
    }
  }

  /** Sets the cookbook's count to 0 once its activity has been seen. */
  function markSeen(cookbookId: string) {
    if (!has(cookbookId)) return void refresh()
    // An answer still on its way was counted before the mark.
    latest++
    counts.value = { ...counts.value, [cookbookId]: 0 }
  }

  /** Starts or stops reading: on while the shell's chrome is shown to a signed-in account. */
  function setReading(on: boolean) {
    if (on === wanted) return
    wanted = on
    if (on) {
      const refreshAgain = () => void refresh()
      const handleVisibilityChange = () => {
        if (document.visibilityState === 'visible') refreshAgain()
      }
      window.addEventListener('online', refreshAgain)
      document.addEventListener('visibilitychange', handleVisibilityChange)
      stops = [() => window.removeEventListener('online', refreshAgain), () => document.removeEventListener('visibilitychange', handleVisibilityChange)]
      void refresh()
    } else {
      stops.forEach((stop) => stop())
      stops = []
      drop()
    }
  }

  watch(
    () => session.account?.id,
    (account) => {
      drop()
      if (account) void refresh()
    },
  )
  onHouseholdChanged(() => {
    drop()
    void refresh()
  })

  return { counts, total, has, getCount, refresh, markSeen, setReading }
})
