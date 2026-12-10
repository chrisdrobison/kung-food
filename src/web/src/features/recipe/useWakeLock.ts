import { onBeforeUnmount, onMounted, ref } from 'vue'

export interface WakeLockSource {
  request(type: 'screen'): Promise<WakeLockSentinel>
}

/** Keeps the screen on while the calling component is mounted; `unavailable` says the browser has none or refused it. */
export function useWakeLock(source: () => WakeLockSource | undefined = () => navigator.wakeLock) {
  let sentinel: WakeLockSentinel | null = null
  let closed = false
  let asking = false
  const unavailable = ref(false)

  async function acquire() {
    const lock = source()
    if (!lock) {
      unavailable.value = true
      return
    }
    if (closed || asking || (sentinel && !sentinel.released)) return
    asking = true
    try {
      const granted = await lock.request('screen')
      if (closed) await granted.release()
      else {
        sentinel = granted
        unavailable.value = false
      }
    } catch {
      // Refused, for example while the page is hidden or the battery is low; the screen may then sleep as usual.
      unavailable.value = true
    } finally {
      asking = false
    }
  }

  const onVisible = () => {
    if (document.visibilityState === 'visible') void acquire()
  }

  onMounted(() => {
    document.addEventListener('visibilitychange', onVisible)
    void acquire()
  })

  onBeforeUnmount(() => {
    closed = true
    document.removeEventListener('visibilitychange', onVisible)
    void sentinel?.release().catch(() => {})
    sentinel = null
  })

  return { unavailable }
}
