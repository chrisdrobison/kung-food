import type { CookLogVerdictKind, Fraction } from '@/api'
import { ratioToString } from '@/kitchen'
import { parseScale } from '@/features/recipe/recipeView'

export const NOTE_MAX_LENGTH = 1000
export const VERDICT_NOTE_MAX_LENGTH = 200

export const verdictOptions: { label: string; value: CookLogVerdictKind }[] = [
  { label: 'Loved', value: 'Loved' },
  { label: 'Liked', value: 'Liked' },
  { label: 'Tolerated', value: 'Tolerated' },
  { label: 'Refused', value: 'Refused' },
]

export const verdictTone = (verdict: CookLogVerdictKind) =>
  ({ Loved: 'good', Liked: 'good', Tolerated: 'caution', Refused: 'bad' } as const)[verdict]

const pad = (value: number) => String(value).padStart(2, '0')

/** Today's calendar date on this device as `yyyy-MM-dd`. */
export const todayLocal = (now = new Date()) => `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`

export const dayNumber = (date: string) => {
  const [year, month, day] = date.split('-').map(Number)
  return Date.UTC(year!, month! - 1, day!) / 86_400_000
}

export const dateInWords = (date: string) =>
  new Date(dayNumber(date) * 86_400_000).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' })

/** "today", "yesterday", "3 days ago", "5 weeks ago", then the date in words. */
export function whenWords(date: string, today: string): string {
  const days = dayNumber(today) - dayNumber(date)
  if (days <= 0) return 'today'
  if (days === 1) return 'yesterday'
  if (days < 14) return `${days} days ago`
  if (days < 60) return `${Math.floor(days / 7)} weeks ago`
  return `on ${dateInWords(date)}`
}

export const timesWords = (times: number) => (times === 1 ? 'Cooked once' : `Cooked ${times} times`)

/** The scale as the recipe page keeps it ("1", "1/2") from the API's exact fraction. */
export const scaleText = (fraction: Fraction) => {
  const text = `${fraction.numerator}/${fraction.denominator}`
  return ratioToString(parseScale(text))
}

/** The exact fraction for a scale text, or null when it is not a whole number or fraction above zero. */
export function fractionOfScale(text: string): Fraction | null {
  const match = /^\s*([1-9]\d{0,5})(?:\s*\/\s*([1-9]\d{0,5}))?\s*$/.exec(text)
  if (!match) return null
  return { numerator: Number(match[1]), denominator: Number(match[2] ?? 1) }
}
