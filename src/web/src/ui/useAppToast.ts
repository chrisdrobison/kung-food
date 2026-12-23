import { useToast } from '@nuxt/ui/composables/useToast'

const ERROR_DURATION = 8000
const ACTION_DURATION = 8000

/** A short message that fades by itself. */
export function useAppToast() {
  const toast = useToast()
  return {
    say: (title: string, action?: { label: string; run: () => void }) =>
      toast.add({
        title,
        actions: action ? [{ label: action.label, color: 'neutral', variant: 'outline', onClick: action.run }] : undefined,
        duration: action ? ACTION_DURATION : undefined,
      }).id,
    /** Tells of something that did not work: read out at once, and shown for longer. */
    fail: (message: string, title?: string) =>
      toast.add({
        title: title ?? message,
        description: title ? message : undefined,
        color: 'error',
        icon: 'lucide:triangle-alert',
        type: 'foreground',
        duration: ERROR_DURATION,
        ui: { description: 'whitespace-pre-line' },
      }).id,
    take: (id: string | number) => toast.remove(id),
    clear: () => toast.clear(),
  }
}
