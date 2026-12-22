import { readdirSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { type ParsedIngredientLine, parseIngredientLine, createRational, ratioToString } from './index'

interface Fraction {
  n: string | number
  d: string | number
}

interface Row {
  id: string
  input: string
  expect: {
    parsed: boolean
    quantity?: { kind: string; amount: Fraction; to?: Fraction; unit?: string }
    food?: string
    note?: string
  }
}

const fixtureDirectory = resolve(import.meta.dirname, '../../../fixtures/kitchen/parse')

const rows: Row[] = readdirSync(fixtureDirectory)
  .filter((name) => name.endsWith('.json'))
  .sort()
  .flatMap((name) => (JSON.parse(readFileSync(join(fixtureDirectory, name), 'utf8')) as { rows: Row[] }).rows)

const fraction = (f: Fraction) => ratioToString(createRational(BigInt(f.n), BigInt(f.d)))

function describeExpected(expected: Row['expect']) {
  if (!expected.parsed) return 'unparsed'
  const q = expected.quantity
  const quantity = q ? `${q.kind} ${fraction(q.amount)}${q.to ? `..${fraction(q.to)}` : ''} ${q.unit ?? '-'}` : null
  return { quantity, food: expected.food, note: expected.note ?? null }
}

function describeActual(line: ParsedIngredientLine) {
  if (line.food === undefined) return 'unparsed'
  const q = line.quantity
  const quantity = q
    ? `${q.kind} ${ratioToString(q.lo)}${q.hi ? `..${ratioToString(q.hi)}` : ''} ${q.unit?.code ?? '-'}`
    : null
  return { quantity, food: line.food, note: line.note ?? null }
}

describe('Ingredient line golden fixtures', () => {
  it('reads the shared parser fixture files', () => {
    expect(rows.length).toBeGreaterThanOrEqual(60)
  })

  it.each(rows.map((row) => [row.id, row] as const))('%s', (_id, row) => {
    const parsed = parseIngredientLine(row.input)

    expect(describeActual(parsed)).toEqual(describeExpected(row.expect))
    expect(parsed.original).toBe(row.input)
  })
})

describe('parseIngredientLine', () => {
  it('reads one and a half exactly', () => {
    const parsed = parseIngredientLine('1 1/2 cups flour, sifted')

    expect(parsed.quantity && ratioToString(parsed.quantity.lo)).toBe('3/2')
    expect(parsed.quantity?.unit?.code).toBe('cup')
    expect(parsed.food).toBe('flour')
    expect(parsed.note).toBe('sifted')
  })

  it('never throws and keeps the original for arbitrary text', () => {
    const pieces = ['1', '0', '1/2', '1/0', '0.5', '.5', ',', '(', ')', ' ', '½', '-', '–', ' to ', 'of', 'cup', 'c', 'T', 'fl oz', 'can', 'to taste', '🍅', '99999999999999999999999']
    let seed = 12345
    const next = (max: number) => {
      seed = (seed * 1103515245 + 12345) % 2147483648
      return seed % max
    }
    for (let i = 0; i < 2000; i++) {
      const text = Array.from({ length: next(14) }, () => pieces[next(pieces.length)]).join('')
      expect(parseIngredientLine(text).original).toBe(text)
    }
  })
})
