import { onBeforeUnmount, ref } from 'vue'
import { readStamp } from './menuTimes'

const everySeconds = 15

/** The device's clock to the minute, kept current while the page is open and read again when it is shown. */
export function useNowStamp() {
  const now = ref(readStamp(new Date()))
  const tick = () => (now.value = readStamp(new Date()))
  const timer = setInterval(tick, everySeconds * 1000)
  document.addEventListener('visibilitychange', tick)
  onBeforeUnmount(() => {
    clearInterval(timer)
    document.removeEventListener('visibilitychange', tick)
  })
  return now
}
