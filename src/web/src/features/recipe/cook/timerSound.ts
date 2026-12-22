const BEEP_EVERY_MS = 900
export const ALARM_MS = 10_000

type AudioContextClass = new () => AudioContext

const findAudioContextClass = (): AudioContextClass | undefined =>
  typeof window === 'undefined'
    ? undefined
    : (window.AudioContext ?? (window as unknown as { webkitAudioContext?: AudioContextClass }).webkitAudioContext)

/** A synthesised alarm: no audio file. Every call is safe where audio is missing or blocked. */
export function createTimerSound() {
  let context: AudioContext | null = null

  /** Call inside the tap that starts a timer: browsers allow audio later only if a tap created or resumed the context. */
  function unlock() {
    try {
      const Context = findAudioContextClass()
      if (!Context) return
      context ??= new Context()
      if (context.state === 'suspended') void context.resume().catch(() => {})
    } catch {
      context = null
    }
  }

  function beep() {
    const ctx = context
    if (!ctx) return
    ;[880, 660].forEach((frequency, at) => {
      const oscillator = ctx.createOscillator()
      const gain = ctx.createGain()
      const begin = ctx.currentTime + at * 0.22
      oscillator.frequency.value = frequency
      gain.gain.setValueAtTime(0.25, begin)
      gain.gain.exponentialRampToValueAtTime(0.001, begin + 0.2)
      oscillator.connect(gain)
      gain.connect(ctx.destination)
      oscillator.start(begin)
      oscillator.stop(begin + 0.2)
    })
  }

  /** Repeats a two-tone beep for ten seconds; the returned function stops it sooner. */
  function play(): () => void {
    unlock()
    if (!context) return () => {}
    const began = Date.now()
    let id: ReturnType<typeof setInterval> | undefined
    const stop = () => {
      if (id !== undefined) clearInterval(id)
      id = undefined
    }
    const playTones = () => {
      if (Date.now() - began >= ALARM_MS) return stop()
      try {
        beep()
      } catch {
        stop()
      }
    }
    playTones()
    id = setInterval(playTones, BEEP_EVERY_MS)
    return stop
  }

  function close() {
    const ctx = context
    context = null
    try {
      void ctx?.close().catch(() => {})
    } catch {
      // Already closed.
    }
  }

  return { unlock, play, close }
}
