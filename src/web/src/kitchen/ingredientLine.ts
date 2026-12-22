import { type Quantity, createExactQuantity, createRangeQuantity } from './quantity'
import { type Rational, add, compare, createRational } from './rational'
import * as Units from './units'
import type { Unit } from './units'

export interface ParsedIngredientLine {
  /** The text exactly as given. */
  readonly original: string
  /** The amount and unit; absent when the line has none or could not be read. */
  readonly quantity?: Quantity
  /** Absent only when the line could not be read. */
  readonly food?: string
  readonly note?: string
}

const GLYPHS: Readonly<Record<string, Rational>> = {
  '½': createRational(1n, 2n),
  '⅓': createRational(1n, 3n),
  '⅔': createRational(2n, 3n),
  '¼': createRational(1n, 4n),
  '¾': createRational(3n, 4n),
  '⅕': createRational(1n, 5n),
  '⅖': createRational(2n, 5n),
  '⅗': createRational(3n, 5n),
  '⅘': createRational(4n, 5n),
  '⅙': createRational(1n, 6n),
  '⅚': createRational(5n, 6n),
  '⅛': createRational(1n, 8n),
  '⅜': createRational(3n, 8n),
  '⅝': createRational(5n, 8n),
  '⅞': createRational(7n, 8n),
}

const ALIASES = new Map<string, Unit>()
const addAliases = (unit: Unit, ...names: string[]) => names.forEach((name) => ALIASES.set(name, unit))
addAliases(Units.Cup, 'cup', 'cups', 'c', 'C')
addAliases(Units.Tablespoon, 'tbsp', 'tbsps', 'tablespoon', 'tablespoons', 'tbs', 'tbl', 'T')
addAliases(Units.Teaspoon, 'tsp', 'tsps', 'teaspoon', 'teaspoons', 't')
addAliases(Units.FluidOunce, 'floz')
addAliases(Units.Pint, 'pt', 'pint', 'pints')
addAliases(Units.Quart, 'qt', 'quart', 'quarts')
addAliases(Units.Gallon, 'gal', 'gallon', 'gallons')
addAliases(Units.Milliliter, 'ml', 'milliliter', 'milliliters', 'millilitre', 'millilitres')
addAliases(Units.Liter, 'l', 'L', 'liter', 'liters', 'litre', 'litres')
addAliases(Units.Gram, 'g', 'gm', 'gram', 'grams')
addAliases(Units.Kilogram, 'kg', 'kilogram', 'kilograms')
addAliases(Units.Ounce, 'oz', 'ounce', 'ounces')
addAliases(Units.Pound, 'lb', 'lbs', 'pound', 'pounds')

const PACKAGE_WORDS = new Set([
  'can', 'cans', 'jar', 'jars', 'package', 'packages', 'pkg', 'pkgs', 'bottle', 'bottles',
  'box', 'boxes', 'bag', 'bags', 'carton', 'cartons', 'tin', 'tins',
])

interface Reading {
  readonly value: Rational
  readonly end: number
  readonly valid: boolean
}

const isDigit = (c: string | undefined) => c !== undefined && c >= '0' && c <= '9'
const isAsciiLetter = (c: string | undefined) => c !== undefined && ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))

function readDigits(s: string, start: number) {
  let end = start
  while (isDigit(s[end])) end++
  return s.slice(start, end)
}

function readIfTerminated(s: string, value: Rational, end: number): Reading | null {
  const next = s[end]
  return isDigit(next) || next === '/' ? null : { value, end, valid: true }
}

function readFraction(s: string, start: number): Reading | null {
  const numerator = readDigits(s, start)
  const slash = start + numerator.length
  if (numerator.length === 0 || s[slash] !== '/') return null
  const denominator = readDigits(s, slash + 1)
  if (denominator.length === 0) return null
  const end = slash + 1 + denominator.length
  const d = BigInt(denominator)
  return d === 0n ? { value: createRational(0n), end, valid: false } : { value: createRational(BigInt(numerator), d), end, valid: true }
}

function readDecimalPoint(s: string, at: number): { fraction: string; end: number } | null {
  if (s[at] !== '.') return null
  const fraction = readDigits(s, at + 1)
  return fraction.length === 0 ? null : { fraction, end: at + 1 + fraction.length }
}

const fromDecimal = (whole: string, fraction: string) => createRational(BigInt(`0${whole}${fraction}`), 10n ** BigInt(fraction.length))

function readNumber(s: string, start: number): Reading | null {
  const whole = readDigits(s, start)
  const i = start + whole.length
  if (whole.length === 0) {
    const glyph = GLYPHS[s[i] ?? '']
    if (glyph) return readIfTerminated(s, glyph, i + 1)
    const point = readDecimalPoint(s, i)
    return point ? readIfTerminated(s, fromDecimal('', point.fraction), point.end) : null
  }

  const w = createRational(BigInt(whole))
  if (s[i] === '-') {
    const hyphenGlyph = GLYPHS[s[i + 1] ?? '']
    if (hyphenGlyph) {
      const hyphenated = readIfTerminated(s, add(w, hyphenGlyph), i + 2)
      if (hyphenated) return hyphenated
    } else {
      const part = readFraction(s, i + 1)
      if (part?.valid && compare(part.value, createRational(1n)) < 0) {
        const hyphenated = readIfTerminated(s, add(w, part.value), part.end)
        if (hyphenated) return hyphenated
      }
    }
  }
  const glyphAt = s[i] === ' ' ? i + 1 : i
  const mixedGlyph = GLYPHS[s[glyphAt] ?? '']
  if (mixedGlyph) {
    const mixed = readIfTerminated(s, add(w, mixedGlyph), glyphAt + 1)
    if (mixed) return mixed
  }
  if (s[i] === ' ') {
    const mixedFraction = readFraction(s, i + 1)
    if (mixedFraction) return mixedFraction.valid ? readIfTerminated(s, add(w, mixedFraction.value), mixedFraction.end) : mixedFraction
  }
  if (s[i] === '/') {
    const simple = readFraction(s, start)
    if (simple) return simple.valid ? readIfTerminated(s, simple.value, simple.end) : simple
  }
  const point = readDecimalPoint(s, i)
  if (point) {
    const decimal = readIfTerminated(s, fromDecimal(whole, point.fraction), point.end)
    if (decimal) return decimal
  }
  return readIfTerminated(s, w, i)
}

function findRangeSeparatorEnd(line: string, from: number): number | null {
  let i = from
  if (line[i] === ' ') i++
  if (line[i] === '-' || line[i] === '–' || line[i] === '—') {
    i++
    return line[i] === ' ' ? i + 1 : i
  }
  return i === from + 1 && line.slice(i, i + 3).toLowerCase() === 'to ' ? i + 3 : null
}

function readToken(line: string, start: number): { token: string; end: number } {
  let end = start
  while (isAsciiLetter(line[end])) end++
  const token = line.slice(start, end)
  if (line[end] === '.') end++
  const next = line[end]
  return next === undefined || next === ' ' || next === ',' || next === '(' ? { token, end } : { token: '', end: start }
}

function readUnit(line: string, from: number): { unit?: Unit; end: number } {
  const start = line[from] === ' ' ? from + 1 : from
  const { token, end } = readToken(line, start)
  if (token.length === 0) return { end: from }
  const lower = token.toLowerCase()
  if ((lower === 'fl' || lower === 'fluid') && line[end] === ' ') {
    const next = readToken(line, end + 1)
    if (['oz', 'ounce', 'ounces'].includes(next.token.toLowerCase())) return { unit: Units.FluidOunce, end: next.end }
  }
  const unit = ALIASES.get(token.length === 1 ? token : lower)
  return unit ? { unit, end } : { end: from }
}

const join = (first: string | undefined, second: string | undefined) =>
  first && second ? `${first}, ${second}` : first || second || undefined

const stripLeadingOf = (text: string) => (text.slice(0, 3).toLowerCase() === 'of ' ? text.slice(3).trim() : text)

function readLeadingWord(text: string) {
  let length = 0
  while (isAsciiLetter(text[length])) length++
  return text.slice(0, length)
}

function splitFoodAndNote(text: string): { food: string; note?: string } {
  const at = text.search(/[,(]/)
  if (at < 0) return { food: text }
  const food = text.slice(0, at).trim()
  if (text[at] === ',') return { food, note: join(text.slice(at + 1).trim(), undefined) }
  const close = text.indexOf(')', at)
  const inner = text.slice(at + 1, close < 0 ? text.length : close).trim()
  const after = close < 0 ? '' : text.slice(close + 1).trim().replace(/^,+/, '').trim()
  return { food, note: join(inner, after) }
}

/** Reads a pack after a count ("x 400g tins") into the note; never multiplies it. */
function readPack(rest: string): { note: string; rest: string } | null {
  if (rest.length < 3 || !'xX×'.includes(rest.charAt(0))) return null
  const start = rest[1] === ' ' ? 2 : 1
  const size = readNumber(rest, start)
  if (!size?.valid) return null
  const { unit, end } = readUnit(rest, size.end)
  if (!unit) return null
  let note = rest.slice(start, end)
  let after = rest.slice(end).trim()
  const word = readLeadingWord(after)
  if (PACKAGE_WORDS.has(word.toLowerCase())) {
    note = `${note} ${word}`
    after = stripLeadingOf(after.slice(word.length).trim())
  }
  return { note, rest: after }
}

const SUBSTANCE = /[\p{L}\p{N}]/u
const WHITESPACE = /[\s﻿]+/g

function parseLine(line: string): { quantity?: Quantity; food: string; note?: string } | null {
  let quantity: Quantity | undefined
  let end = 0
  const first = readNumber(line, 0)
  if (first) {
    if (!first.valid) return null
    end = first.end
    let high: Reading | undefined
    const afterSeparator = findRangeSeparatorEnd(line, end)
    const candidate = afterSeparator === null ? null : readNumber(line, afterSeparator)
    if (candidate) {
      if (!candidate.valid || compare(candidate.value, first.value) < 0) return null
      high = candidate
      end = candidate.end
    }
    if (!high && line[end] === '-' && isAsciiLetter(line[end + 1])) {
      end = 0
    } else {
      const read = readUnit(line, end)
      end = read.end
      quantity = high ? createRangeQuantity(first.value, high.value, read.unit) : createExactQuantity(first.value, read.unit)
    }
  }

  let rest = stripLeadingOf(line.slice(end).trim())
  let leadingNote: string | undefined
  const pack = quantity && !quantity.unit ? readPack(rest) : null
  if (pack) {
    leadingNote = pack.note
    rest = pack.rest
  } else if (rest.startsWith('(')) {
    const close = rest.indexOf(')')
    leadingNote = rest.slice(1, close < 0 ? rest.length : close).trim()
    rest = close < 0 ? '' : rest.slice(close + 1).trim()
    const word = readLeadingWord(rest)
    if (PACKAGE_WORDS.has(word.toLowerCase())) {
      leadingNote = leadingNote.length === 0 ? word : `${leadingNote} ${word}`
      rest = stripLeadingOf(rest.slice(word.length).trim())
    }
  }

  let { food, note } = splitFoodAndNote(rest)
  if (food.toLowerCase().endsWith(' to taste')) {
    note = join(food.slice(-8), note)
    food = food.slice(0, -9).trim()
  }
  if (!SUBSTANCE.test(food) || '-–—'.includes(food.charAt(0))) return null
  return { quantity, food, note: join(leadingNote, note) }
}

/** Reads one free-text ingredient line into an exact quantity, unit, food and note. Never throws. */
export function parseIngredientLine(text: string): ParsedIngredientLine {
  const parsed = parseLine(text.replaceAll('⁄', '/').replace(WHITESPACE, ' ').trim())
  return parsed ? { original: text, ...parsed } : { original: text }
}
