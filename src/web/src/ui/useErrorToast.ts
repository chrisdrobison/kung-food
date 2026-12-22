import { toValue, watch, type MaybeRefOrGetter } from 'vue'
import { useAppToast } from './useAppToast'

/** Shows each problem as a toast when it is set, and takes the toast away when the problem is cleared. */
export function useErrorToast(problem: MaybeRefOrGetter<string | null | undefined>, title?: MaybeRefOrGetter<string | undefined>) {
  const toast = useAppToast()
  let shown: string | number | undefined

  // Sync, so clearing a problem and setting the same words again in one go still shows a second toast.
  watch(
    () => toValue(problem),
    (message) => {
      if (shown !== undefined) toast.take(shown)
      shown = message ? toast.fail(message, toValue(title)) : undefined
    },
    { flush: 'sync' },
  )
}
