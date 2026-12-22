import { readdirSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { type CountNames, type Quantity, type Rational, type UnitSystem, createRational, ratioToString } from '@/kitchen'

interface Fraction {
  n: string | number
  d: string | number
}

interface FixtureRow {
  id: string
  input: { kind: string; amount?: Fraction; to?: Fraction; unit?: string }
  scale: Fraction
  view?: string
  names?: CountNames
  tolerance: Fraction
  expect: { text: string }
}

const directory = resolve(import.meta.dirname, '../../../fixtures/kitchen')

const rows: FixtureRow[] = readdirSync(directory)
  .filter((name) => name.endsWith('.json'))
  .sort()
  .flatMap((name) => (JSON.parse(readFileSync(join(directory, name), 'utf8')) as { rows: FixtureRow[] }).rows)

const formatFraction = (f: Fraction | undefined) => (f === undefined ? undefined : ratioToString(createRational(BigInt(f.n), BigInt(f.d))))

/**
 * The golden fixture row with this input, scale and view at the default tolerance, or undefined.
 * A to-taste row is found by view alone, because scaling cannot change it.
 */
export function makeFixtureRowFor(
  quantity: Quantity,
  names: CountNames | undefined,
  factor: Rational,
  view: UnitSystem,
) {
  return rows.find((row) => {
    if (row.input.kind !== quantity.kind || (row.view ?? 'us') !== view || formatFraction(row.tolerance) !== '1/20') return false
    if (quantity.kind === 'toTaste') return true
    return (
      formatFraction(row.input.amount) === ratioToString(quantity.lo) &&
      formatFraction(row.input.to) === (quantity.hi ? ratioToString(quantity.hi) : undefined) &&
      row.input.unit === quantity.unit?.code &&
      row.names?.singular === names?.singular &&
      formatFraction(row.scale) === ratioToString(factor)
    )
  })
}
