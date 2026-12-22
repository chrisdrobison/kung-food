import { readdirSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { type Quantity, calculateAnchorFactor, calculateAnchorFactorByEach, calculateAnchorFactorByWeight, offerAnchorMultiplier, approximate, createExactQuantity, findUnit, createRangeQuantity, createRational, ratioToString, toTaste } from './index'

interface Fraction {
  n: string | number
  d: string | number
}

interface Row {
  id: string
  line: { kind: string; amount?: Fraction; to?: Fraction; unit?: string }
  have: { amount: Fraction; unit?: string }
  by?: 'weight' | 'each'
  lineGrams?: Fraction
  each?: Fraction
  expect: { refused?: boolean; factor?: Fraction; offer?: Fraction }
}

const fixtureDirectory = resolve(import.meta.dirname, '../../../fixtures/kitchen/anchor')

const rows: Row[] = readdirSync(fixtureDirectory)
  .filter((name) => name.endsWith('.json'))
  .sort()
  .flatMap((name) => (JSON.parse(readFileSync(join(fixtureDirectory, name), 'utf8')) as { rows: Row[] }).rows)

const fraction = (value: Fraction) => createRational(BigInt(value.n), BigInt(value.d))
const readText = (value: Fraction | undefined) => (value ? ratioToString(fraction(value)) : null)

function toLineQuantity(input: Row['line']): Quantity {
  if (input.kind === 'toTaste') return toTaste()
  const unit = input.unit === undefined ? undefined : findUnit(input.unit)
  const amount = fraction(input.amount!)
  if (input.kind === 'exact') return createExactQuantity(amount, unit)
  if (input.kind === 'approximate') return approximate(amount, unit)
  return createRangeQuantity(amount, fraction(input.to!), unit)
}

describe('Anchor golden fixtures', () => {
  it('reads the shared fixture files', () => {
    expect(rows.filter((row) => !row.by).length).toBeGreaterThanOrEqual(30)
    expect(rows.filter((row) => row.by === 'weight').length).toBeGreaterThan(0)
    expect(rows.filter((row) => row.by === 'each').length).toBeGreaterThan(0)
  })

  it.each(rows.map((row) => [row.id, row] as const))('%s', (_id, row) => {
    const unit = row.have.unit === undefined ? undefined : findUnit(row.have.unit)
    const have = fraction(row.have.amount)
    const factor =
      row.by === 'weight'
        ? calculateAnchorFactorByWeight(toLineQuantity(row.line), have, unit!, fraction(row.lineGrams!))
        : row.by === 'each'
          ? calculateAnchorFactorByEach(toLineQuantity(row.line), have, fraction(row.each!))
          : calculateAnchorFactor(toLineQuantity(row.line), have, unit)

    expect(factor && ratioToString(factor)).toBe(readText(row.expect.factor))
    if (factor) expect((offerAnchorMultiplier(factor) && ratioToString(offerAnchorMultiplier(factor)!)) ?? null).toBe(readText(row.expect.offer))
    else expect(row.expect.refused).toBe(true)
  })
})
