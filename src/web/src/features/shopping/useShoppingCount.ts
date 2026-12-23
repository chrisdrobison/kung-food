import { computed, onScopeDispose, ref, watch } from 'vue'
import { onHouseholdChanged } from '@/features/household/householdChange'
import { onOfflineCleared } from '@/features/offline/offlineStore'
import { useSessionStore } from '@/features/session/useSessionStore'
import { useShoppingList } from './useShoppingList'

/** How many items on the household's list are not ticked, kept up to date while `setReading(true)` and 0 otherwise. */
export function useShoppingCount() {
  const session = useSessionStore()
  const shopping = useShoppingList()
  const reading = ref(false)
  const count = computed(() =>
    reading.value ? (shopping.list.value?.aisles ?? []).flatMap((aisle) => aisle.items).filter((item) => !item.checked).length : 0,
  )
  let stops: Array<() => void> = []

  function readList() {
    if (reading.value && (session.account || session.mayWorkOffline)) void shopping.catchUpQuietly()
  }

  /** Starts or stops reading and following the list. */
  function setReading(on: boolean) {
    if (on === reading.value) return
    reading.value = on
    if (on) {
      // Both drop the held list first, so reading again fills it for who is here now.
      stops = [shopping.follow(), onHouseholdChanged(readList), onOfflineCleared(readList)]
      readList()
    } else {
      stops.forEach((stop) => stop())
      stops = []
    }
  }

  watch(() => session.account?.id, readList)
  onScopeDispose(() => setReading(false))

  return { count, setReading }
}
