import { readdirSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { type Quantity, anchorFactor, anchorOffer, approximate, exact, findUnit, range, ratio, ratioToString, toTaste } from './index'

interface Fraction {
  n: string | number
  d: string | number
}

interface Row {
  id: string
  line: { kind: string; amount?: Fraction; to?: Fraction; unit?: string }
  have: { amount: Fraction; unit?: string }
  expect: { refused?: boolean; factor?: Fraction; offer?: Fraction }
}

const fixtureDirectory = resolve(import.meta.dirname, '../../../fixtures/kitchen/anchor')

const rows: Row[] = readdirSync(fixtureDirectory)
  .filter((name) => name.endsWith('.json'))
  .sort()
  .flatMap((name) => (JSON.parse(readFileSync(join(fixtureDirectory, name), 'utf8')) as { rows: Row[] }).rows)

const fraction = (value: Fraction) => ratio(BigInt(value.n), BigInt(value.d))
const text = (value: Fraction | undefined) => (value ? ratioToString(fraction(value)) : null)

function line(input: Row['line']): Quantity {
  if (input.kind === 'toTaste') return toTaste()
  const unit = input.unit === undefined ? undefined : findUnit(input.unit)
  const amount = fraction(input.amount!)
  if (input.kind === 'exact') return exact(amount, unit)
  if (input.kind === 'approximate') return approximate(amount, unit)
  return range(amount, fraction(input.to!), unit)
}

describe('Anchor golden fixtures', () => {
  it('reads the shared fixture files', () => {
    expect(rows.length).toBeGreaterThanOrEqual(30)
  })

  it.each(rows.map((row) => [row.id, row] as const))('%s', (_id, row) => {
    const unit = row.have.unit === undefined ? undefined : findUnit(row.have.unit)
    const factor = anchorFactor(line(row.line), fraction(row.have.amount), unit)

    expect(factor && ratioToString(factor)).toBe(text(row.expect.factor))
    if (factor) expect((anchorOffer(factor) && ratioToString(anchorOffer(factor)!)) ?? null).toBe(text(row.expect.offer))
    else expect(row.expect.refused).toBe(true)
  })
})
