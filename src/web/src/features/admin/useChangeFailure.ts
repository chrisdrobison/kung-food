import { onBeforeUnmount, ref } from 'vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { formatNamedFailure } from './adminChangeText'

/** Tells why a panel's change did not work, naming what it was for once the panel no longer shows it. */
export function useChangeFailure(isShown: (id: string) => boolean) {
  const toast = useAppToast()
  const failure = ref<string | null>(null)
  useErrorToast(failure)
  let left = false
  onBeforeUnmount(() => (left = true))

  const hasLeft = (id: string) => left || !isShown(id)

  function reportFailure(target: { id: string; name: string }, message: string) {
    if (hasLeft(target.id)) toast.fail(formatNamedFailure(target.name, message))
    else failure.value = message
  }

  return { failure, reportFailure, hasLeft }
}
