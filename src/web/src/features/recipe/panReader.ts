import { type Pan, type PanUnit, type Rational, compare, createRational, sign } from '@/kitchen'

const NUMBER = String.raw`\d+(?:\.\d+)?(?:\s+\d+/\d+)?|\d+/\d+`
const UNIT = String.raw`(?:\s*-?\s*(?:(inch(?:es)?|in|cm)(?![a-z])|["″”]))?`
const BY = String.raw`\s*(?:x|×|-?\s*by\s*-?)\s*`
const SINGLE = String.raw`(${NUMBER})${UNIT}`
const RECTANGLE = String.raw`(${NUMBER})${UNIT}${BY}(${NUMBER})${UNIT}`
const SHAPE = String.raw`(?:\s+(round|square))?`

const typedRectangle = new RegExp(String.raw`^${RECTANGLE}$`, 'i')
const typedSingle = new RegExp(String.raw`^${SINGLE}${SHAPE}$`, 'i')
const sizeInSentence = new RegExp(String.raw`(?<![\d./])(?:${RECTANGLE}|${SINGLE})(?![\d])`, 'gi')
const panWords = new RegExp(String.raw`^(?:\s*\([^)]*\))?((?:[\s-]+[a-z]+){0,4}?)[\s-]+(?:pan|tin|dish|skillet|plate|springform)\b`, 'i')
const notReadWords = new Set(['bundt', 'tube', 'ring', 'muffin', 'cup', 'cups', 'cupcake', 'mini', 'quart', 'quarts'])

function parseNumber(text: string): Rational | null {
  const mixed = /^(?:(\d+)\s+)?(\d+)\/(\d+)$/.exec(text)
  if (mixed) {
    const bottom = BigInt(mixed[3]!)
    return bottom === 0n ? null : createRational(BigInt(mixed[1] ?? 0) * bottom + BigInt(mixed[2]!), bottom)
  }
  const [whole = '', places = ''] = text.split('.')
  return createRational(BigInt(whole + places), 10n ** BigInt(places.length))
}

function parseUnit(...codes: (string | undefined)[]): PanUnit {
  const code = codes.find((candidate) => candidate)?.toLowerCase()
  return code === 'cm' ? 'cm' : 'in'
}

function build(shape: 'round' | 'square' | 'rectangle', first: string, second: string | undefined, unit: PanUnit): Pan | null {
  const size = parseNumber(first)
  const other = second === undefined ? size : parseNumber(second)
  if (!size || !other || sign(size) <= 0 || sign(other) <= 0) return null
  if (shape !== 'rectangle') return { shape, size, unit }
  return compare(size, other) === 0 ? { shape: 'square', size, unit } : { shape, width: size, length: other, unit }
}

/** A pan typed as `9x13`, `8 in square` or `23 cm round`; a size alone is round, and no unit is inches. Null for anything else, and for a size of zero. */
export function readPan(text: string): Pan | null {
  const value = text.trim()
  const rectangle = typedRectangle.exec(value)
  if (rectangle) return build('rectangle', rectangle[1]!, rectangle[3], parseUnit(rectangle[4], rectangle[2]))
  const single = typedSingle.exec(value)
  if (!single) return null
  return build(single[3]?.toLowerCase() === 'square' ? 'square' : 'round', single[1]!, undefined, parseUnit(single[2]))
}

function findPanInSentence(sentence: string): Pan | null {
  for (const match of sentence.matchAll(sizeInSentence)) {
    const tail = panWords.exec(sentence.slice(match.index + match[0].length))
    if (!tail) continue
    const words = tail[1]!.toLowerCase().split(/[\s-]+/).filter(Boolean)
    if (words.some((word) => notReadWords.has(word))) continue
    const isRectangle = match[3] !== undefined
    const unitCode = isRectangle ? match[4] ?? match[2] : match[6]
    if (isRectangle) {
      const pan = build('rectangle', match[1]!, match[3], parseUnit(unitCode))
      if (pan) return pan
      continue
    }
    const shape = words.find((word) => word === 'round' || word === 'square')
    if (!unitCode && words[0] !== 'round' && words[0] !== 'square') continue
    if (words.includes('loaf')) continue
    const pan = build(shape === 'square' ? 'square' : 'round', match[5]!, undefined, parseUnit(unitCode))
    if (pan) return pan
  }
  return null
}

/** The first pan a step names: a size with a pan, tin, dish, skillet, plate or springform after it in the same sentence. Null when none does. */
export function findPanInSteps(steps: readonly string[]): Pan | null {
  for (const step of steps) {
    for (const sentence of step.split(/(?<=[.!?])\s+/)) {
      const pan = findPanInSentence(sentence)
      if (pan) return pan
    }
  }
  return null
}

function formatNumber(value: Rational): string {
  if (value.d === 1n) return `${value.n}`
  for (let places = 1; places <= 6; places++) {
    const scaled = value.n * 10n ** BigInt(places)
    if (scaled % value.d === 0n) {
      const digits = (scaled / value.d).toString().padStart(places + 1, '0')
      return `${digits.slice(0, -places)}.${digits.slice(-places)}`
    }
  }
  const whole = value.n / value.d
  return whole === 0n ? `${value.n}/${value.d}` : `${whole} ${value.n % value.d}/${value.d}`
}

/** The pan written the one way the dialog fills a field with: `9 in round`, `8 in square`, `9x13 in`, `23 cm round`. */
export function formatPanInput(pan: Pan): string {
  if (pan.shape === 'rectangle') return `${formatNumber(pan.width)}x${formatNumber(pan.length)} ${pan.unit}`
  return `${formatNumber(pan.size)} ${pan.unit} ${pan.shape}`
}

/** How a pan reads: `Round, 9 in across`, `Square, 8 in`, `Rectangle, 9 × 13 in`. */
export function describePan(pan: Pan): string {
  if (pan.shape === 'rectangle') return `Rectangle, ${formatNumber(pan.width)} × ${formatNumber(pan.length)} ${pan.unit}`
  return pan.shape === 'round' ? `Round, ${formatNumber(pan.size)} ${pan.unit} across` : `Square, ${formatNumber(pan.size)} ${pan.unit}`
}
