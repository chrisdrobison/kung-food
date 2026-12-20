import { useToast } from '@nuxt/ui/composables'

/** A short note that fades by itself. */
export function useAppToast() {
  const toast = useToast()
  return { say: (title: string) => toast.add({ title, duration: 4000 }) }
}
