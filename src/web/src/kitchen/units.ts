import { type Ratio, divide, ratio } from './rational'

export type Dimension = 'volume' | 'mass'
export type UnitSystem = 'us' | 'metric'

export interface Unit {
  readonly code: string
  readonly dimension: Dimension
  readonly system: UnitSystem
  /** Exact factor to the base unit of the dimension: mL for volume, g for mass. */
  readonly toBase: Ratio
}

const unit = (code: string, dimension: Dimension, system: UnitSystem, toBase: Ratio): Unit => ({
  code,
  dimension,
  system,
  toBase,
})

// 1 US gallon is 231 cubic inches and 1 inch is 2.54 cm, so 231 * 16.387064 mL.
const gallonMl = ratio(3785411784n, 1_000_000n)
const poundG = ratio(45359237n, 100_000n)
const part = (whole: Ratio, by: bigint) => divide(whole, ratio(by))

export const Gallon = unit('gal', 'volume', 'us', gallonMl)
export const Quart = unit('qt', 'volume', 'us', part(gallonMl, 4n))
export const Pint = unit('pt', 'volume', 'us', part(gallonMl, 8n))
export const Cup = unit('cup', 'volume', 'us', part(gallonMl, 16n))
export const FluidOunce = unit('floz', 'volume', 'us', part(gallonMl, 128n))
export const Tablespoon = unit('tbsp', 'volume', 'us', part(gallonMl, 256n))
export const Teaspoon = unit('tsp', 'volume', 'us', part(gallonMl, 768n))
export const UsLegalCup = unit('cup-us-legal', 'volume', 'us', ratio(240n))

export const Milliliter = unit('ml', 'volume', 'metric', ratio(1n))
export const Liter = unit('l', 'volume', 'metric', ratio(1000n))
export const MetricCup = unit('cup-metric', 'volume', 'metric', ratio(250n))

export const Gram = unit('g', 'mass', 'metric', ratio(1n))
export const Kilogram = unit('kg', 'mass', 'metric', ratio(1000n))
export const Ounce = unit('oz', 'mass', 'us', part(poundG, 16n))
export const Pound = unit('lb', 'mass', 'us', poundG)

export const allUnits: readonly Unit[] = [
  Teaspoon, Tablespoon, FluidOunce, Cup, Pint, Quart, Gallon, UsLegalCup,
  Milliliter, Liter, MetricCup,
  Gram, Kilogram, Ounce, Pound,
]

export const findUnit = (code: string): Unit | undefined => allUnits.find((u) => u.code === code)
