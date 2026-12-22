import { toDayNumber } from '@/features/cookLog/cookLog'

export type UseByTone = 'bad' | 'caution' | 'muted'

const weekdays = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']
const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** The weekday of a `yyyy-MM-dd` date. */
export const getWeekday = (date: string) => weekdays[new Date(toDayNumber(date) * 86_400_000).getUTCDay()]!

function formatShortDate(date: string, today: string) {
  const [year, month, day] = date.split('-').map(Number)
  const sameYear = date.slice(0, 4) === today.slice(0, 4)
  return `${day} ${months[month! - 1]}${sameYear ? '' : ` ${year}`}`
}

/** What a stock's use-by date says on the row, by calendar days on this device: both dates are `yyyy-MM-dd`. Null when there is no date. */
export function formatUseByWords(useBy: string | null | undefined, today: string): { text: string; tone: UseByTone } | null {
  if (!useBy) return null
  const days = toDayNumber(useBy) - toDayNumber(today)
  if (days < 0) return { text: `Use-by date was ${formatShortDate(useBy, today)}`, tone: 'bad' }
  if (days === 0) return { text: 'Use by today', tone: 'caution' }
  if (days === 1) return { text: 'Use by tomorrow', tone: 'caution' }
  if (days <= 6) return { text: `Use by ${getWeekday(useBy)}`, tone: 'muted' }
  return { text: `Use by ${formatShortDate(useBy, today)}`, tone: 'muted' }
}
