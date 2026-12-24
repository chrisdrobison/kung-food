import { type Rational, compare, createRational, findUnit, fractionGlyphs, ratioToString } from '@/kitchen'
import { readAmountText } from './quantityText'
import type { LineDraft } from './recipeEditor'

const unitNames: Record<string, string> = { ml: 'mL', l: 'L', floz: 'fl oz', 'cup-us-legal': 'US legal cup', 'cup-metric': 'metric cup' }

function writeNumber({ n, d }: Rational, decimal: boolean) {
  if (decimal && (n * 1000n) % d === 0n) return `${Number(n) / Number(d)}`
  const whole = n / d
  const rest = n % d
  if (rest === 0n) return `${whole}`
  const fraction = fractionGlyphs.get(ratioToString(createRational(rest, d)))
  if (whole === 0n) return fraction ?? `${rest}/${d}`
  return fraction ? `${whole}${fraction}` : `${whole} ${rest}/${d}`
}

/** The amount in the unit it was written in, never converted or rounded; one that cannot be read stays as typed. */
function writeAmount({ quantity, unit }: LineDraft['chips']) {
  const reading = readAmountText(quantity)
  const amount = reading.ok ? reading.amount : undefined
  const decimal = findUnit(unit)?.system === 'metric'
  const number = amount ? [amount.lo, ...(amount.hi ? [amount.hi] : [])].map((end) => writeNumber(end, decimal)).join(' to ') : quantity.trim()
  const several = amount !== undefined && compare(amount.hi ?? amount.lo, createRational(1n)) > 0
  const name = unitNames[unit] ?? unit
  return `${number} ${several && name.endsWith('cup') ? `${name}s` : name}`.trim()
}

/** A line as it reads when closed; no amount for a line saved as typed. */
export function describeLine({ readable, text, chips }: LineDraft): { amount: string; name: string } {
  const food = chips.food.trim()
  if (!readable || !food) return { amount: '', name: text.trim() }
  const note = chips.note.trim()
  return { amount: writeAmount(chips), name: note ? `${food}, ${note}` : food }
}

export const formatShownLine = (line: LineDraft) => {
  const { amount, name } = describeLine(line)
  return `${amount} ${name}`.trim()
}
