import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { type Pan, offerAnchorMultiplier, calculatePanFactor, createRational, ratioToString } from './index'

interface Fraction {
  n: string
  d: string
}

interface PanRow {
  shape: 'round' | 'square' | 'rectangle'
  size?: Fraction
  width?: Fraction
  length?: Fraction
  unit: 'in' | 'cm'
}

interface Row {
  id: string
  recipe: PanRow
  yours: PanRow
  expect: { refused?: boolean; factor?: Fraction; offer?: Fraction }
}

const makeRows = (JSON.parse(readFileSync(resolve(import.meta.dirname, '../../../fixtures/kitchen/pan/pan.json'), 'utf8')) as { rows: Row[] }).rows

const fraction = (value: Fraction) => createRational(BigInt(value.n), BigInt(value.d))
const readText = (value: Fraction | undefined) => (value ? ratioToString(fraction(value)) : null)

function toPan(row: PanRow): Pan {
  if (row.shape === 'rectangle') return { shape: 'rectangle', width: fraction(row.width!), length: fraction(row.length!), unit: row.unit }
  return { shape: row.shape, size: fraction(row.size!), unit: row.unit }
}

describe('Pan golden fixtures', () => {
  it('reads the shared fixture file', () => {
    expect(makeRows.length).toBeGreaterThanOrEqual(15)
  })

  it.each(makeRows.map((row) => [row.id, row] as const))('%s', (_id, row) => {
    const factor = calculatePanFactor(toPan(row.recipe), toPan(row.yours))

    expect(factor && ratioToString(factor)).toBe(readText(row.expect.factor))
    if (factor) expect((offerAnchorMultiplier(factor) && ratioToString(offerAnchorMultiplier(factor)!)) ?? null).toBe(readText(row.expect.offer))
    else expect(row.expect.refused).toBe(true)
  })
})
