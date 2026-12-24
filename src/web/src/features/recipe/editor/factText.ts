import type { YieldDetail } from '@/api'
import { compare, createRational, sign } from '@/kitchen'
import { formatAmount, fromFraction, readAmountText, toFraction, type Amount } from './quantityText'

/** The most a yield amount may be, as the API holds it. */
const YIELD_AMOUNT_MAX = createRational(100000n)
export const MINUTES_MAX = 10080
export const UNIT_MAX_LENGTH = 60

export type MakesReading = { ok: true; value: YieldDetail | null } | { ok: false; message: string }

/** The amount at the start of the text, the longest run of words that reads as one, and the words after it. */
function splitMakes(text: string): { amount?: Amount; unit: string } {
  const words = text.split(/\s+/)
  for (let count = words.length; count > 0; count--) {
    const reading = readAmountText(words.slice(0, count).join(' '))
    if (reading.ok && reading.amount) return { amount: reading.amount, unit: words.slice(count).join(' ') }
  }
  return { unit: text }
}

/** Reads "6 servings", "6 to 8 servings", "9 squares" or words with no amount. */
export function readMakes(text: string): MakesReading {
  const trimmed = text.trim()
  if (trimmed === '') return { ok: true, value: null }
  const { amount, unit } = splitMakes(trimmed)
  const refuse = (message: string) => ({ ok: false, message }) as const
  if (amount) {
    if (sign(amount.lo) <= 0) return refuse('Enter what it makes with an amount above 0, or leave it empty.')
    if (compare(amount.hi ?? amount.lo, YIELD_AMOUNT_MAX) > 0) return refuse('Enter an amount of 100000 or less.')
    // The parser reads no range that goes down, and leaves its second amount with the words.
    const goesDown = !amount.hi && /^to\s+[\d¼-¾⅐-⅞]/i.test(unit)
    if (goesDown || (amount.hi && compare(amount.hi, amount.lo) <= 0)) return refuse('Enter an amount above the first one, or leave it empty.')
  }
  if (unit.length > UNIT_MAX_LENGTH) return refuse(`Keep the unit to ${UNIT_MAX_LENGTH} characters or fewer.`)
  return {
    ok: true,
    value: {
      amount: amount ? toFraction(amount.lo) : null,
      amountTo: amount?.hi ? toFraction(amount.hi) : null,
      unit: unit || (amount ? 'servings' : null),
    },
  }
}

export function formatMakes(stored: YieldDetail | null | undefined): string {
  if (!stored) return ''
  try {
    if (!stored.amount) return stored.unit ?? ''
    const amount = formatAmount({ lo: fromFraction(stored.amount), hi: stored.amountTo ? fromFraction(stored.amountTo) : undefined })
    return `${amount} ${stored.unit ?? 'servings'}`
  } catch {
    return stored.unit ?? ''
  }
}

export type TimeReading = { ok: true; minutes: number | null } | { ok: false }

const timePattern = /^(?:(.+?)\s*(?:hours?|hrs?|h)\.?,?)?\s*(?:(?:and\s+)?(\d+)\s*(?:minutes?|mins?|m)?\.?)?$/i

function readHours(text: string | undefined) {
  if (text === undefined) return 0
  const reading = readAmountText(text)
  return reading.ok && reading.amount && !reading.amount.hi ? Number(reading.amount.lo.n * 60n) / Number(reading.amount.lo.d) : NaN
}

/** Reads "45", "45 min", "1 hr 15 min", "1:15" or "1 1/2 hours" as whole minutes. */
export function readTime(text: string): TimeReading {
  const trimmed = text.trim()
  if (trimmed === '') return { ok: true, minutes: null }
  const clock = /^(\d+):([0-5]\d)$/.exec(trimmed)
  const match = timePattern.exec(trimmed)
  const minutes = clock ? Number(clock[1]) * 60 + Number(clock[2]) : match ? readHours(match[1]) + Number(match[2] ?? 0) : NaN
  return Number.isInteger(minutes) && minutes >= 1 && minutes <= MINUTES_MAX ? { ok: true, minutes } : { ok: false }
}
