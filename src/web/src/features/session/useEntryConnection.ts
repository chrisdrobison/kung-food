import { computed, onBeforeUnmount, onMounted, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { getReturnTarget } from './sessionGuard'
import { useProvidersStore } from './useProvidersStore'
import { useSessionStore } from './useSessionStore'

/**
 * For sign in and register: says when the ways are off for want of a connection, notices it dropping,
 * and leaves when a session is found once it returns.
 */
export function useEntryConnection(isSubmitting: () => boolean) {
  const session = useSessionStore()
  const providers = useProvidersStore()
  const route = useRoute()
  const router = useRouter()
  const offline = computed(() => session.status === 'unreachable' || providers.reconnecting)

  // Synchronous, so that the ways are never on in between, and a submit is still marked as running.
  watch(
    () => session.status,
    (status, before) => {
      if (before !== 'unreachable') return
      if (status === 'signedOut') void providers.reload()
      else if (status === 'signedIn' && !isSubmitting()) void router.replace(getReturnTarget(route))
    },
    { flush: 'sync' },
  )

  const askWhetherServerAnswers = () => void session.reload()
  onMounted(() => window.addEventListener('offline', askWhetherServerAnswers))
  onBeforeUnmount(() => window.removeEventListener('offline', askWhetherServerAnswers))

  return { offline }
}
