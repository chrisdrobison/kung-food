const pad = (value: number) => String(value).padStart(2, '0')
const dayMs = 86_400_000

const parse = (date: string) => {
  const [year, month, day] = date.split('-').map(Number)
  return Date.UTC(year!, month! - 1, day!)
}
const format = (ms: number) => {
  const at = new Date(ms)
  return `${at.getUTCFullYear()}-${pad(at.getUTCMonth() + 1)}-${pad(at.getUTCDate())}`
}

/** Whether the text is a real calendar date written `yyyy-MM-dd`. */
export function isDate(text: string | undefined | null): text is string {
  if (!text || !/^\d{4}-\d{2}-\d{2}$/.test(text)) return false
  return format(parse(text)) === text
}

export const addDays = (date: string, days: number) => format(parse(date) + days * dayMs)

/** Days from Monday: 0 for Monday, 6 for Sunday. */
const sinceMonday = (date: string) => (new Date(parse(date)).getUTCDay() + 6) % 7

/** The Monday of the week the date is in. Calendar dates only: no time zone is applied. */
export const mondayOf = (date: string) => addDays(date, -sinceMonday(date))

export const isMonday = (date: string) => sinceMonday(date) === 0

/** The seven dates of the week that starts on the Monday. */
export const weekDays = (monday: string) => Array.from({ length: 7 }, (_, at) => addDays(monday, at))

/** Today's calendar date on this device. */
export const localDate = (now = new Date()) => `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`

const shown = (date: string, options: Intl.DateTimeFormatOptions) =>
  new Date(parse(date)).toLocaleDateString('en-GB', { ...options, timeZone: 'UTC' })

export const weekdayName = (date: string) => shown(date, { weekday: 'long' })
export const dayMonth = (date: string) => shown(date, { day: 'numeric', month: 'long' })
export const dayInWords = (date: string) => `${weekdayName(date)} ${dayMonth(date)}`

/** "14 to 20 December", or with both months when the week crosses one, and the year when it crosses that. */
export function weekInWords(monday: string) {
  const sunday = addDays(monday, 6)
  const year = (date: string) => shown(date, { year: 'numeric' })
  if (year(monday) !== year(sunday)) return `${dayMonth(monday)} ${year(monday)} to ${dayMonth(sunday)} ${year(sunday)}`
  const start = shown(monday, { day: 'numeric' })
  const monthOf = (date: string) => shown(date, { month: 'long' })
  return monthOf(monday) === monthOf(sunday)
    ? `${start} to ${dayMonth(sunday)} ${year(sunday)}`
    : `${dayMonth(monday)} to ${dayMonth(sunday)} ${year(sunday)}`
}

/** "Thursday", with the date when it is more than six days after today. */
export function plannedWords(date: string, today: string) {
  const ahead = (parse(date) - parse(today)) / dayMs
  return ahead > 6 ? dayInWords(date) : weekdayName(date)
}

/** When the week was put on the shopping list, as this device reads the time: "Wednesday 16 December at 14:05". */
export function addedWords(at: string) {
  const when = new Date(at)
  const day = when.toLocaleDateString('en-GB', { weekday: 'long', day: 'numeric', month: 'long' })
  return `${day} at ${when.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })}`
}
