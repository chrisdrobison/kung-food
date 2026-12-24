import type { CountNames, DisplayAmount, DisplayTerm, DisplayedQuantity } from './displayTypes'
import { ONE, compare, floor, createRational, ratioToString, sign, subtract } from './rational'
import { Kilogram, Liter } from './units'

export const fractionGlyphs: ReadonlyMap<string, string> = new Map([
  ['1/2', '½'],
  ['1/3', '⅓'],
  ['2/3', '⅔'],
  ['1/4', '¼'],
  ['3/4', '¾'],
  ['1/8', '⅛'],
  ['3/8', '⅜'],
  ['5/8', '⅝'],
  ['7/8', '⅞'],
])

function formatFraction(term: DisplayTerm): string {
  const whole = floor(term.amount)
  const remainder = subtract(term.amount, createRational(whole))
  if (sign(remainder) === 0) {
    return `${whole}`
  }
  const glyph = fractionGlyphs.get(ratioToString(remainder))
  if (!glyph) {
    throw new Error(`No fraction glyph for ${ratioToString(remainder)}.`)
  }
  return whole === 0n ? glyph : `${whole}${glyph}`
}

function formatDecimal(term: DisplayTerm): string {
  const whole = floor(term.amount)
  const fractional = subtract(term.amount, createRational(whole))
  if ((fractional.n * 1000n) % fractional.d !== 0n) {
    throw new Error(`${ratioToString(term.amount)} has more than three decimals.`)
  }
  const digits = ((fractional.n * 1000n) / fractional.d).toString().padStart(3, '0').replace(/0+$/, '')
  return digits.length === 0 ? `${whole}` : `${whole}.${digits}`
}

function formatAmount(term: DisplayTerm): string {
  return term.unit === Liter || term.unit === Kilogram ? formatDecimal(term) : formatFraction(term)
}

function formatUnitName(term: DisplayTerm): string {
  switch (term.unit?.code) {
    case 'cup':
      return compare(term.amount, ONE) > 0 ? 'cups' : 'cup'
    case 'ml':
      return 'mL'
    case 'l':
      return 'L'
    default:
      return term.unit!.code
  }
}

const renderTerm = (term: DisplayTerm) => (term.unit ? `${formatAmount(term)} ${formatUnitName(term)}` : formatAmount(term))

const renderAmount = (amount: DisplayAmount) =>
  amount.form === 'pinch' ? 'a pinch' : amount.terms.map(renderTerm).join(' + ')

function renderLowEnd(low: DisplayAmount, high: DisplayAmount): string {
  const [only, other] = [low.terms[0], high.terms[0]]
  return low.form === 'measure' && high.form === 'measure' && low.terms.length === 1 && high.terms.length === 1 &&
    only!.unit === other!.unit
    ? formatAmount(only!)
    : renderAmount(low)
}

const isCount = (amount: DisplayAmount) => amount.terms.length === 1 && amount.terms[0]!.unit === undefined

/** The noun agrees with the displayed amount: singular up to and including 1 (but not 0), plural otherwise. */
export function renderDisplayed(displayed: DisplayedQuantity, names?: CountNames): string {
  if (displayed.kind === 'toTaste' || !displayed.low) {
    return 'to taste'
  }
  let text = displayed.high
    ? `${renderLowEnd(displayed.low, displayed.high)} to ${renderAmount(displayed.high)}`
    : renderAmount(displayed.low)
  if (names && isCount(displayed.low)) {
    const last = (displayed.high ?? displayed.low).terms[0]!.amount
    text = `${text} ${sign(last) > 0 && compare(last, ONE) <= 0 ? names.singular : names.plural}`
  }
  return displayed.kind === 'approximate' ? `about ${text}` : text
}
