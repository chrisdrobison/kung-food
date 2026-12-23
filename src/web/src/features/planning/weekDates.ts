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
const countDaysSinceMonday = (date: string) => (new Date(parse(date)).getUTCDay() + 6) % 7

/** The Monday of the week the date is in. Calendar dates only: no time zone is applied. */
export const getMonday = (date: string) => addDays(date, -countDaysSinceMonday(date))

export const isMonday = (date: string) => countDaysSinceMonday(date) === 0

/** The seven dates of the week that starts on the Monday. */
export const listWeekDays = (monday: string) => Array.from({ length: 7 }, (_, at) => addDays(monday, at))

/** Today's calendar date on this device. */
export const getTodayDate = (now = new Date()) => `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`

const formatDate = (date: string, options: Intl.DateTimeFormatOptions) =>
  new Date(parse(date)).toLocaleDateString('en-GB', { ...options, timeZone: 'UTC' })

export const formatWeekday = (date: string) => formatDate(date, { weekday: 'long' })
export const formatDayMonth = (date: string) => formatDate(date, { day: 'numeric', month: 'long' })
/** "Fri 25 Dec". */
export const formatShortDayMonth = (date: string) => `${formatDate(date, { weekday: 'short' })} ${formatDate(date, { day: 'numeric', month: 'short' })}`
/** "Mon 14": the weekday's three letters and the day of the month. */
export const formatShortDay = (date: string) => `${formatDate(date, { weekday: 'short' })} ${formatDate(date, { day: 'numeric' })}`
export const formatDayInWords = (date: string) => `${formatWeekday(date)} ${formatDayMonth(date)}`

/** "Sunday 27". */
export const formatWeekdayNumber = (date: string) => `${formatWeekday(date)} ${formatDate(date, { day: 'numeric' })}`

/** "21 to 27 December", with both months when the week crosses one, and years unless the whole week is in today's. `short` writes "Dec". */
export function formatWeekInWords(monday: string, today: string, short = false) {
  const sunday = addDays(monday, 6)
  const readYear = (date: string) => date.slice(0, 4)
  const month = short ? ('short' as const) : ('long' as const)
  const formatMonth = (date: string) => formatDate(date, { month }).slice(0, short ? 3 : undefined)
  const formatEnd = (date: string) => `${formatDate(date, { day: 'numeric' })} ${formatMonth(date)}`
  if (readYear(monday) !== readYear(sunday)) return `${formatEnd(monday)} ${readYear(monday)} to ${formatEnd(sunday)} ${readYear(sunday)}`
  const year = readYear(sunday) === readYear(today) ? '' : ` ${readYear(sunday)}`
  const start = formatMonth(monday) === formatMonth(sunday) ? formatDate(monday, { day: 'numeric' }) : formatEnd(monday)
  return `${start} to ${formatEnd(sunday)}${year}`
}

/** "Thursday", with the date when it is more than six days after today. */
export function formatPlannedDay(date: string, today: string) {
  const ahead = (parse(date) - parse(today)) / dayMs
  return ahead > 6 ? formatDayInWords(date) : formatWeekday(date)
}
