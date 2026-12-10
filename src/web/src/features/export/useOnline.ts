import { onBeforeUnmount, onMounted, ref } from 'vue'

/** Whether the browser says it has a connection; it follows the browser's online and offline events. */
export function useOnline() {
  const online = ref(typeof navigator === 'undefined' || navigator.onLine !== false)
  const update = () => (online.value = navigator.onLine !== false)

  onMounted(() => {
    window.addEventListener('online', update)
    window.addEventListener('offline', update)
  })
  onBeforeUnmount(() => {
    window.removeEventListener('online', update)
    window.removeEventListener('offline', update)
  })

  return online
}
