import { readdirSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import {
  type DisplayAmount,
  type DisplayedQuantity,
  type Quantity,
  type UnitSystem,
  approximate,
  displayQuantity,
  createExactQuantity,
  findUnit,
  createRangeQuantity,
  ratioToString,
  createRational,
  renderDisplayed,
  scale,
  toTaste,
  displayWeightView,
} from './index'

interface Fraction {
  n: string | number
  d: string | number
}

interface ExpectedTerm {
  amount: Fraction
  unit?: string
}

interface ExpectedAmount {
  form: string
  exact: boolean
  terms: ExpectedTerm[]
}

interface Row {
  id: string
  input: { kind: string; amount?: Fraction; to?: Fraction; unit?: string }
  scale: Fraction
  view?: string
  names?: { singular: string; plural: string }
  tolerance: Fraction
  expect: { kind: string; low?: ExpectedAmount; high?: ExpectedAmount; text: string }
}

const fixtureDirectory = resolve(import.meta.dirname, '../../../fixtures/kitchen')

const rows: Row[] = readdirSync(fixtureDirectory)
  .filter((name) => name.endsWith('.json'))
  .sort()
  .flatMap((name) => (JSON.parse(readFileSync(join(fixtureDirectory, name), 'utf8')) as { rows: Row[] }).rows)

const fraction = (value: Fraction) => createRational(BigInt(value.n), BigInt(value.d))

function toInputQuantity(input: Row['input']): Quantity {
  if (input.kind === 'toTaste') {
    return toTaste()
  }
  const unit = input.unit === undefined ? undefined : findUnit(input.unit)
  const amount = fraction(input.amount!)
  switch (input.kind) {
    case 'exact':
      return createExactQuantity(amount, unit)
    case 'approximate':
      return approximate(amount, unit)
    case 'range':
      return createRangeQuantity(amount, fraction(input.to!), unit)
    default:
      throw new Error(`Unknown input kind '${input.kind}'.`)
  }
}

function describeExpected(amount?: ExpectedAmount) {
  if (!amount) {
    return null
  }
  const terms = amount.terms.map((t) => ({ amount: ratioToString(fraction(t.amount)), unit: t.unit ?? null }))
  return { form: amount.form, exact: amount.exact, terms }
}

function describeActual(amount: DisplayAmount | null) {
  if (!amount) {
    return null
  }
  const terms = amount.terms.map((t) => ({ amount: ratioToString(t.amount), unit: t.unit?.code ?? null }))
  return { form: amount.form, exact: amount.isExact, terms }
}

function describeShown(shown: DisplayedQuantity) {
  return { kind: shown.kind, low: describeActual(shown.low), high: describeActual(shown.high) }
}

describe('Kitchen golden fixtures', () => {
  it('reads the shared fixture files', () => {
    expect(rows.length).toBeGreaterThan(0)
  })

  it.each(rows.map((row) => [row.id, row] as const))('%s', (_id, row) => {
    const view = (row.view ?? 'us') as UnitSystem
    const shown = displayQuantity(scale(toInputQuantity(row.input), fraction(row.scale)), view, fraction(row.tolerance))

    expect(describeShown(shown)).toEqual({
      kind: row.expect.kind,
      low: describeExpected(row.expect.low),
      high: describeExpected(row.expect.high),
    })
    expect(renderDisplayed(shown, row.names)).toBe(row.expect.text)
  })
})

interface WeightViewRow {
  id: string
  input: Row['input']
  weight?: { grams: Fraction; gramsTo?: Fraction; source?: 'usda' | 'household' }
  scale: Fraction
  view?: UnitSystem
  expect: { text: string; estimate: boolean }
}

const weightViewDirectory = join(fixtureDirectory, 'weight-view')

const weightViewRows: WeightViewRow[] = readdirSync(weightViewDirectory)
  .filter((name) => name.endsWith('.json'))
  .sort()
  .flatMap((name) => (JSON.parse(readFileSync(join(weightViewDirectory, name), 'utf8')) as { rows: WeightViewRow[] }).rows)

describe('Weight view golden fixtures', () => {
  it('reads the shared fixture files', () => {
    expect(weightViewRows.length).toBeGreaterThanOrEqual(60)
  })

  it.each(weightViewRows.map((row) => [row.id, row] as const))('%s', (_id, row) => {
    const estimate = row.weight
      ? {
          grams: fraction(row.weight.grams),
          ...(row.weight.gramsTo ? { gramsTo: fraction(row.weight.gramsTo) } : {}),
          ...(row.weight.source ? { source: row.weight.source } : {}),
        }
      : undefined
    const shown = displayWeightView(toInputQuantity(row.input), estimate, fraction(row.scale), row.view ?? 'metric')

    expect(shown.text).toBe(row.expect.text)
    expect(shown.isEstimate).toBe(row.expect.estimate)
  })
})
