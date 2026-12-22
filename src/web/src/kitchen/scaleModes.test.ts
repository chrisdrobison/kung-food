import { readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import {
  type Quantity,
  type ScaleMode,
  approximate,
  displayByScaleMode,
  createExactQuantity,
  findUnit,
  resolveScaleMode,
  isNotScaled,
  createRangeQuantity,
  createRational,
  renderDisplayed,
  shouldTasteAndAdjust,
  toTaste,
  displayWeightView,
} from './index'

interface Fraction {
  n: string | number
  d: string | number
}

interface Row {
  id: string
  input: { kind: string; amount?: Fraction; to?: Fraction; unit?: string }
  scale: Fraction
  mode: ScaleMode
  view?: 'us' | 'metric' | 'weight'
  names?: { singular: string; plural: string }
  weight?: { grams: Fraction }
  expect: { text: string; tasteAndAdjust: boolean; notScaled?: boolean }
}

const fixtureDirectory = resolve(import.meta.dirname, '../../../fixtures/kitchen/scale-modes')

const readRows = <T>(name: string) => (JSON.parse(readFileSync(join(fixtureDirectory, name), 'utf8')) as { rows: T[] }).rows

const rows = readRows<Row>('scale-modes.json')

interface LineRow {
  id: string
  foodMode: ScaleMode
  lineNote: string | null
  expect: ScaleMode
}

const lineRows = readRows<LineRow>('line-modes.json')

const fraction = (value: Fraction) => createRational(BigInt(value.n), BigInt(value.d))

function toInputQuantity(input: Row['input']): Quantity {
  if (input.kind === 'toTaste') return toTaste()
  const unit = input.unit === undefined ? undefined : findUnit(input.unit)
  const amount = fraction(input.amount!)
  if (input.kind === 'exact') return createExactQuantity(amount, unit)
  if (input.kind === 'approximate') return approximate(amount, unit)
  return createRangeQuantity(amount, fraction(input.to!), unit)
}

describe('Scale mode golden fixtures', () => {
  it('reads the shared fixture files', () => {
    expect(rows.length).toBeGreaterThanOrEqual(30)
  })

  it.each(rows.map((row) => [row.id, row] as const))('%s', (_id, row) => {
    const quantity = toInputQuantity(row.input)
    const factor = fraction(row.scale)
    let text: string
    if (row.view === 'weight') {
      const estimate = row.weight ? { grams: fraction(row.weight.grams) } : undefined
      const shown = displayWeightView(quantity, estimate, factor, 'metric', undefined, row.mode)
      text = (shown.isEstimate ? '~' : '') + renderDisplayed(shown.shown, row.names)
    } else {
      text = renderDisplayed(displayByScaleMode(quantity, factor, row.mode, row.view ?? 'us'), row.names)
    }

    expect(text).toBe(row.expect.text)
    expect(shouldTasteAndAdjust(quantity, factor, row.mode)).toBe(row.expect.tasteAndAdjust)
    expect(isNotScaled(quantity, factor, row.mode)).toBe(row.expect.notScaled ?? false)
  })
})

describe('Line scale mode golden fixtures', () => {
  it('reads the shared fixture file', () => {
    expect(lineRows.length).toBeGreaterThanOrEqual(40)
  })

  it.each(lineRows.map((row) => [row.id, row] as const))('%s', (_id, row) => {
    expect(resolveScaleMode(row.foodMode, row.lineNote)).toBe(row.expect)
  })
})
