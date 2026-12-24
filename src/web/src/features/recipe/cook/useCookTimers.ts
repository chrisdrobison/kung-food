import { computed, onBeforeUnmount, ref, watch } from 'vue'
import {
  sortByUrgency,
  formatClock,
  formatTimeSinceEnd,
  getMillisecondsLeft,
  readTimers,
  settle,
  formatShortDuration,
  createStartedTimer,
  buildTimerId,
  addMinuteTo,
  writeTimers,
  type CookTimer,
  type TimerState,
} from './cookTimers'
import type { StepTime } from './stepTimes'
import { createTimerSound } from './timerSound'

const SOUND_KEY = 'kf-cook-sound'
const VIBRATION = [250, 120, 250, 120, 250]

export interface TimerRow {
  id: string
  step: number
  name: string
  state: TimerState
  clock: string
  endedAgo: string | null
  /** Where the timer's time starts in its step's text, what it was set for and what is left of it. */
  start: number
  seconds: number
  leftMs: number
}

const readSoundOn = () => {
  try {
    return localStorage.getItem(SOUND_KEY) !== 'off'
  } catch {
    return true
  }
}

/** The timers of one recipe: time left is always worked out from the wall clock, never by counting ticks. */
export function useCookTimers(recipeId: string, version: number, stepName: (step: number) => string) {
  const timers = ref<CookTimer[]>(readTimers(recipeId, version))
  const now = ref(Date.now())
  const soundOn = ref(readSoundOn())
  const announcement = ref('')
  const sound = createTimerSound()
  let stopAlarm: (() => void) | null = null

  const getTimerName = (timer: CookTimer) => {
    const base = stepName(timer.step)
    const others = timers.value.filter((other) => buildTimerId(other) !== buildTimerId(timer))
    const elsewhere = others.some((other) => other.step !== timer.step && stepName(other.step) === base)
    const name = elsewhere ? `${base}, step ${timer.step}` : base
    return others.some((other) => other.step === timer.step) ? `${name}, ${formatShortDuration(timer.seconds)}` : name
  }

  const rows = computed<TimerRow[]>(() =>
    sortByUrgency(timers.value, now.value).map((timer) => ({
      id: buildTimerId(timer),
      step: timer.step,
      name: getTimerName(timer),
      state: timer.state,
      clock: formatClock(getMillisecondsLeft(timer, now.value)),
      endedAgo: timer.state === 'done' ? formatTimeSinceEnd(now.value - timer.endsAt) : null,
      start: timer.start,
      seconds: timer.seconds,
      leftMs: getMillisecondsLeft(timer, now.value),
    })),
  )

  const find = (id: string) => timers.value.find((timer) => buildTimerId(timer) === id)
  const replace = (id: string, change: (timer: CookTimer) => CookTimer) => {
    timers.value = timers.value.map((timer) => (buildTimerId(timer) === id ? change(timer) : timer))
  }

  function ring(ended: CookTimer[]) {
    announcement.value = ended.map((timer) => `${getTimerName(timer)} timer is done`).join('. ')
    try {
      navigator.vibrate?.(VIBRATION)
    } catch {
      // Vibration is a courtesy.
    }
    if (!soundOn.value) return
    stopAlarm?.()
    stopAlarm = sound.play()
  }

  function check() {
    const instant = Date.now()
    now.value = instant
    if (document.visibilityState !== 'visible') return
    const result = settle(timers.value, instant)
    if (result.ended.length === 0) return
    timers.value = result.timers
    ring(result.ended)
  }

  watch(timers, (value) => writeTimers(recipeId, version, value), {
    deep: true,
  })

  const interval = setInterval(check, 1000)
  document.addEventListener('visibilitychange', check)
  check()

  onBeforeUnmount(() => {
    clearInterval(interval)
    document.removeEventListener('visibilitychange', check)
    stopAlarm?.()
    sound.close()
  })

  /** Starts a timer for a time in a step and returns its id; a timer already there for that time is left alone. */
  function start(step: number, time: StepTime): { id: string; started: boolean } {
    sound.unlock()
    const id = buildTimerId({ step, start: time.start })
    if (find(id)) return { id, started: false }
    timers.value = [...timers.value, createStartedTimer(step, time.start, time.length, time.seconds, Date.now())]
    now.value = Date.now()
    return { id, started: true }
  }

  const pauseTimer = (id: string) => {
    const instant = Date.now()
    replace(id, (timer) => (timer.state === 'running' ? { ...timer, state: 'paused', leftMs: getMillisecondsLeft(timer, instant) } : timer))
    now.value = instant
  }

  const resume = (id: string) => {
    sound.unlock()
    const instant = Date.now()
    replace(id, (timer) => (timer.state === 'paused' ? { ...timer, state: 'running', endsAt: instant + timer.leftMs } : timer))
    now.value = instant
  }

  const stopRinging = () => {
    stopAlarm?.()
    stopAlarm = null
  }

  const addMinute = (id: string) => {
    sound.unlock()
    if (find(id)?.state === 'done') stopRinging()
    const instant = Date.now()
    replace(id, (timer) => addMinuteTo(timer, instant))
    now.value = instant
  }

  const remove = (id: string) => {
    if (find(id)?.state === 'done') stopRinging()
    timers.value = timers.value.filter((timer) => buildTimerId(timer) !== id)
  }

  function toggleSound() {
    soundOn.value = !soundOn.value
    try {
      localStorage.setItem(SOUND_KEY, soundOn.value ? 'on' : 'off')
    } catch {
      // The choice lasts until the page is closed.
    }
    if (!soundOn.value) stopRinging()
  }

  return {
    timers,
    rows,
    now,
    soundOn,
    announcement,
    start,
    pauseTimer,
    resume,
    addMinute,
    remove,
    toggleSound,
    find,
  }
}
