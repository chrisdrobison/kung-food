import { onBeforeUnmount, ref } from 'vue'
import { getTodayDate } from '@/features/planning/weekDates'

const minute = 60_000

/** The device's date, looked at again each minute and when the page is shown again. `onShownSameDay` is for a return on the same day. */
export function useToday(onShownSameDay: () => void) {
  const today = ref(getTodayDate())

  /** Reads the date and says whether it changed. */
  function readDate() {
    const now = getTodayDate()
    if (now === today.value) return false
    today.value = now
    return true
  }

  const onVisibility = () => {
    if (document.visibilityState === 'visible' && !readDate()) onShownSameDay()
  }
  const timer = setInterval(readDate, minute)
  document.addEventListener('visibilitychange', onVisibility)
  onBeforeUnmount(() => {
    clearInterval(timer)
    document.removeEventListener('visibilitychange', onVisibility)
  })

  return today
}
