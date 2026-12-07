import { onBeforeUnmount, onMounted } from 'vue'

export interface WakeLockSource {
  request(type: 'screen'): Promise<WakeLockSentinel>
}

/** Keeps the screen on while the calling component is mounted; does nothing where the browser has no wake lock. */
export function useWakeLock(source: () => WakeLockSource | undefined = () => navigator.wakeLock) {
  let sentinel: WakeLockSentinel | null = null
  let closed = false
  let asking = false

  async function acquire() {
    const lock = source()
    if (!lock || closed || asking || (sentinel && !sentinel.released)) return
    asking = true
    try {
      const granted = await lock.request('screen')
      if (closed) await granted.release()
      else sentinel = granted
    } catch {
      // Refused, for example while the page is hidden or the battery is low; the screen may then sleep as usual.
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
}
