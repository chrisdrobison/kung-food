export type TimerState = 'running' | 'paused' | 'done'

/** One timer. Running and done ones hold the wall-clock time they end at; a paused one holds what was left. */
export interface CookTimer {
  step: number
  start: number
  length: number
  seconds: number
  state: TimerState
  endsAt: number
  leftMs: number
}

export const buildTimerId = (timer: Pick<CookTimer, 'step' | 'start'>) => `${timer.step}:${timer.start}`

export const getMillisecondsLeft = (timer: CookTimer, now: number) =>
  timer.state === 'running' ? Math.max(0, timer.endsAt - now) : timer.state === 'paused' ? timer.leftMs : 0

export function createStartedTimer(step: number, start: number, length: number, seconds: number, now: number): CookTimer {
  return {
    step,
    start,
    length,
    seconds,
    state: 'running',
    endsAt: now + seconds * 1000,
    leftMs: 0,
  }
}

/** A minute more on a timer; one that is done runs again for exactly a minute. */
export function addMinuteTo(timer: CookTimer, now: number): CookTimer {
  if (timer.state === 'running') return { ...timer, endsAt: timer.endsAt + 60_000 }
  if (timer.state === 'paused') return { ...timer, leftMs: timer.leftMs + 60_000 }
  return { ...timer, state: 'running', endsAt: now + 60_000 }
}

/** Marks every running timer whose end has passed as done, and says which ones just ended. */
export function settle(timers: CookTimer[], now: number): { timers: CookTimer[]; ended: CookTimer[] } {
  const ended: CookTimer[] = []
  const next = timers.map((timer) => {
    if (timer.state !== 'running' || timer.endsAt > now) return timer
    const done: CookTimer = { ...timer, state: 'done' }
    ended.push(done)
    return done
  })
  return { timers: ended.length > 0 ? next : timers, ended }
}

/** Most urgent first: the ones that are done, then the least time left. */
export function sortByUrgency(timers: CookTimer[], now: number): CookTimer[] {
  const rankTimer = (timer: CookTimer) => (timer.state === 'done' ? -1 : getMillisecondsLeft(timer, now))
  return [...timers].sort((a, b) => rankTimer(a) - rankTimer(b) || a.endsAt - b.endsAt)
}

const pad = (value: number) => String(value).padStart(2, '0')

/** m:ss, or h:mm:ss from an hour. */
export function formatClock(ms: number): string {
  const total = Math.ceil(ms / 1000)
  const hours = Math.floor(total / 3600)
  const minutes = Math.floor((total % 3600) / 60)
  const secs = total % 60
  return hours > 0 ? `${hours}:${pad(minutes)}:${pad(secs)}` : `${minutes}:${pad(secs)}`
}

const splitDuration = (seconds: number) => ({
  h: Math.floor(seconds / 3600),
  m: Math.floor((seconds % 3600) / 60),
  s: seconds % 60,
})

/** "30 min", "1 h 15 min", "45 sec". */
export function formatShortDuration(seconds: number): string {
  const { h, m, s } = splitDuration(seconds)
  return [h > 0 && `${h} h`, m > 0 && `${m} min`, s > 0 && `${s} sec`].filter(Boolean).join(' ')
}

/** "30 minute", "1 hour 15 minute": the words before "timer" in a label. */
export function formatSpokenDuration(seconds: number): string {
  const { h, m, s } = splitDuration(seconds)
  return [h > 0 && `${h} hour`, m > 0 && `${m} minute`, s > 0 && `${s} second`].filter(Boolean).join(' ')
}

export const addArticle = (phrase: string) => (/^(8\d?|11|18)\s/.test(phrase) ? `an ${phrase}` : `a ${phrase}`)

/** "8 to 10 minutes" when both ends are whole in the same unit, else each end in full. */
export function formatRange(low: number, high: number): string {
  for (const [unit, size] of [
    ['hours', 3600],
    ['minutes', 60],
    ['seconds', 1],
  ] as const) {
    if (low % size === 0 && high % size === 0 && (size === 1 || low < size * 60)) return `${low / size} to ${high / size} ${unit}`
  }
  return `${formatSpokenDuration(low)} to ${formatSpokenDuration(high)}`
}

/** "ended 2 min ago"; nothing for the first minute. */
export function formatTimeSinceEnd(ms: number): string | null {
  const seconds = Math.floor(ms / 1000)
  if (seconds < 60) return null
  const { h, m } = splitDuration(seconds)
  return `ended ${h > 0 ? `${h} h ${m > 0 ? `${m} min ` : ''}` : `${m} min `}ago`
}

const buildTimersKey = (recipeId: string) => `kf-cook-timers:${recipeId}`

const STATES: TimerState[] = ['running', 'paused', 'done']
const isFiniteNumber = (value: unknown): value is number => typeof value === 'number' && Number.isFinite(value)

/** The timers kept for this session, unless they were saved for another version of the recipe. */
export function readTimers(recipeId: string, version: number): CookTimer[] {
  try {
    const saved = JSON.parse(sessionStorage.getItem(buildTimersKey(recipeId)) ?? 'null') as { version?: unknown; timers?: unknown } | null
    if (!saved || saved.version !== version) {
      sessionStorage.removeItem(buildTimersKey(recipeId))
      return []
    }
    if (!Array.isArray(saved.timers)) return []
    return saved.timers.flatMap((raw: Partial<CookTimer>) =>
      isFiniteNumber(raw.step) &&
      isFiniteNumber(raw.start) &&
      isFiniteNumber(raw.length) &&
      isFiniteNumber(raw.seconds) &&
      isFiniteNumber(raw.endsAt) &&
      isFiniteNumber(raw.leftMs) &&
      STATES.includes(raw.state as TimerState)
        ? [
            {
              step: raw.step,
              start: raw.start,
              length: raw.length,
              seconds: raw.seconds,
              state: raw.state as TimerState,
              endsAt: raw.endsAt,
              leftMs: raw.leftMs,
            },
          ]
        : [],
    )
  } catch {
    return []
  }
}

export function writeTimers(recipeId: string, version: number, timers: CookTimer[]) {
  try {
    if (timers.length === 0) sessionStorage.removeItem(buildTimersKey(recipeId))
    else sessionStorage.setItem(buildTimersKey(recipeId), JSON.stringify({ version, timers }))
  } catch {
    // Without storage the timers last only while cook mode stays open.
  }
}
