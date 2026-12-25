import type { MenuTimelineEntryDetail } from '@/api'
import { formatShortDayMonth, getTodayDate } from '@/features/planning/weekDates'
import { formatMinutes } from '@/features/recipe/servings'

const pad = (value: number) => String(value).padStart(2, '0')

/** Minutes since 1970 of a `yyyy-MM-ddTHH:mm:ss` wall-clock stamp, read as UTC so no time zone or clock change enters. */
export function countStampMinutes(stamp: string) {
  const [year, month, day, hour, minute] = stamp.split(/[-T:]/).map(Number)
  return Date.UTC(year!, month! - 1, day!, hour ?? 0, minute ?? 0) / 60_000
}

export const writeStamp = (minutes: number) => new Date(minutes * 60_000).toISOString().slice(0, 19)

/** The device's clock as a stamp, to the minute. */
export const readStamp = (now: Date) => `${getTodayDate(now)}T${pad(now.getHours())}:${pad(now.getMinutes())}:00`

export const readDay = (stamp: string) => stamp.slice(0, 10)

/** "7:00 pm", from a stamp or a `HH:mm` time. */
export function formatClockTime(stampOrTime: string) {
  const time = stampOrTime.includes('T') ? stampOrTime.slice(11, 16) : stampOrTime
  const hour = Number(time.slice(0, 2))
  return `${hour % 12 || 12}:${time.slice(3, 5)} ${hour < 12 ? 'am' : 'pm'}`
}

/** "2 pm". */
export const formatHourLabel = (hour: number) => `${hour % 12 || 12} ${hour < 12 ? 'am' : 'pm'}`

const countDaysBetween = (from: string, to: string) => (countStampMinutes(`${to}T00:00`) - countStampMinutes(`${from}T00:00`)) / 1440

/** "Wed 7:00 pm", or "Thu 24 Dec, 7:00 pm" when the day is more than six days from `seenFrom`. */
function formatDayAndTime(stamp: string, seenFrom: string) {
  const day = readDay(stamp)
  const written = formatShortDayMonth(day)
  return Math.abs(countDaysBetween(day, seenFrom)) > 6 ? `${written}, ${formatClockTime(stamp)}` : `${written.split(' ')[0]} ${formatClockTime(stamp)}`
}

/** A time of a menu, with its day when it is before the serving day. */
export const formatStampTime = (stamp: string, servingDay: string) => (readDay(stamp) < servingDay ? formatDayAndTime(stamp, servingDay) : formatClockTime(stamp))

/** "in 10 min", "in 1 hr 10 min" or "now". */
export function formatTimeUntil(at: string, now: string) {
  const minutes = countStampMinutes(at) - countStampMinutes(now)
  return minutes <= 0 ? 'now' : `in ${formatMinutes(minutes)}`
}

/** Whether `now` is between midnight of the day of the first start and serving. */
export function isOnTheDay(entries: MenuTimelineEntryDetail[], now: string) {
  const first = entries.find((entry) => entry.kind !== 'Serve')
  const serving = entries.find((entry) => entry.kind === 'Serve')
  return !!first && !!serving && now >= `${readDay(first.at)}T00:00:00` && now <= serving.at
}

export interface NextStep {
  /** "Start cooking Roast lamb with lemon", naming everything at that minute. */
  words: string
  /** "4:20 pm, in 10 min". */
  when: string
  at: string
}

const describeStep = (entry: MenuTimelineEntryDetail) => (entry.kind === 'Serve' ? 'Serve' : `${entry.kind === 'Start' ? 'Start' : 'Start cooking'} ${entry.title}`)

function joinSteps(steps: string[]) {
  const [first, ...rest] = steps
  const all = [first!, ...rest.map((step) => step.charAt(0).toLowerCase() + step.slice(1))]
  return all.length === 1 ? all[0]! : `${all.slice(0, -1).join(', ')} and ${all.at(-1)}`
}

/** What comes next on the day of the menu; null before that day and after serving. `now` is a stamp to the minute. */
export function findNextStep(entries: MenuTimelineEntryDetail[], now: string): NextStep | null {
  if (!isOnTheDay(entries, now)) return null
  const ahead = entries.filter((entry) => entry.at >= now)
  const at = ahead[0]?.at
  if (!at) return null
  const time = readDay(at) === readDay(now) ? formatClockTime(at) : formatDayAndTime(at, readDay(now))
  return { words: joinSteps(ahead.filter((entry) => entry.at === at).map(describeStep)), when: `${time}, ${formatTimeUntil(at, now)}`, at }
}
