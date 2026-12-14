import { watch } from 'vue'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { useSessionStore } from '@/features/session/useSessionStore'
import { useLiveStore } from './useLiveStore'

/** Holds the live connection open while a member is signed in, and closes it when they leave. */
export function useLiveConnection() {
  const session = useSessionStore()
  const household = useHouseholdStore()
  const live = useLiveStore()

  watch(
    () => [session.status, session.account?.id] as const,
    ([status]) => {
      if (status === 'signedIn') live.connect(() => household.resolve())
      else if (status === 'signedOut') live.disconnect()
    },
    { immediate: true },
  )

  watch(
    () => household.householdId,
    (next, previous) => {
      if (previous && next && next !== previous && session.status === 'signedIn') live.connect(() => household.resolve())
    },
  )
}
