import { dayNumber } from '@/features/cookLog/cookLog'

export type UseByTone = 'bad' | 'caution' | 'muted'

const weekdays = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']
const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** The weekday of a `yyyy-MM-dd` date. */
export const weekdayOf = (date: string) => weekdays[new Date(dayNumber(date) * 86_400_000).getUTCDay()]!

function shortDate(date: string, today: string) {
  const [year, month, day] = date.split('-').map(Number)
  const sameYear = date.slice(0, 4) === today.slice(0, 4)
  return `${day} ${months[month! - 1]}${sameYear ? '' : ` ${year}`}`
}

/** What a stock's use-by date says on the row, by calendar days on this device: both dates are `yyyy-MM-dd`. Null when there is no date. */
export function useByWords(useBy: string | null | undefined, today: string): { text: string; tone: UseByTone } | null {
  if (!useBy) return null
  const days = dayNumber(useBy) - dayNumber(today)
  if (days < 0) return { text: `Use-by date was ${shortDate(useBy, today)}`, tone: 'bad' }
  if (days === 0) return { text: 'Use by today', tone: 'caution' }
  if (days === 1) return { text: 'Use by tomorrow', tone: 'caution' }
  if (days <= 6) return { text: `Use by ${weekdayOf(useBy)}`, tone: 'muted' }
  return { text: `Use by ${shortDate(useBy, today)}`, tone: 'muted' }
}
