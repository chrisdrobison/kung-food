import { readdirSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { createRational, ratioToString, scaleYield, calculateServingsFactor, formatYield } from './index'

interface Fraction {
  n: string | number
  d: string | number
}

interface Row {
  id: string
  base: { amount: Fraction; to?: Fraction }
  wanted?: Fraction
  factor?: Fraction
  expect: { refused?: boolean; factor?: Fraction; amount?: Fraction; to?: Fraction; text?: string }
}

const fixtureDirectory = resolve(import.meta.dirname, '../../../fixtures/kitchen/servings')

const rows: Row[] = readdirSync(fixtureDirectory)
  .filter((name) => name.endsWith('.json'))
  .sort()
  .flatMap((name) => (JSON.parse(readFileSync(join(fixtureDirectory, name), 'utf8')) as { rows: Row[] }).rows)

const fraction = (value: Fraction) => createRational(BigInt(value.n), BigInt(value.d))
const readText = (value: Fraction | undefined) => (value ? ratioToString(fraction(value)) : null)

function run(row: Row) {
  const base = fraction(row.base.amount)
  const factor = row.wanted ? calculateServingsFactor(base, fraction(row.wanted)) : fraction(row.factor!)
  return { factor, scaled: scaleYield(base, row.base.to && fraction(row.base.to), factor) }
}

describe('Servings golden fixtures', () => {
  it('reads the shared fixture files', () => {
    expect(rows.length).toBeGreaterThanOrEqual(15)
  })

  it.each(rows.map((row) => [row.id, row] as const))('%s', (_id, row) => {
    if (row.expect.refused) {
      expect(() => run(row)).toThrow(RangeError)
      return
    }
    const { factor, scaled } = run(row)

    if (row.expect.factor) {
      expect(ratioToString(factor)).toBe(readText(row.expect.factor))
    }
    expect(ratioToString(scaled.amount)).toBe(readText(row.expect.amount))
    expect(scaled.amountTo ? ratioToString(scaled.amountTo) : null).toBe(readText(row.expect.to))
    expect(formatYield(scaled)).toBe(row.expect.text)
  })
})
