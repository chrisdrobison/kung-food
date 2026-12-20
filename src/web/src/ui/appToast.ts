import { useToast } from '@nuxt/ui/composables/useToast'

/** A short message that fades by itself. */
export function useAppToast() {
  const toast = useToast()
  return {
    say(title: string) {
      toast.add({ title })
    },
    clear: () => toast.clear(),
  }
}
