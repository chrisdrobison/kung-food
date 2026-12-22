import { type Rational, divide, createRational } from './rational'

export type Dimension = 'volume' | 'mass'
export type UnitSystem = 'us' | 'metric'

export interface Unit {
  readonly code: string
  readonly dimension: Dimension
  readonly system: UnitSystem
  /** Exact factor to the base unit of the dimension: mL for volume, g for mass. */
  readonly toBase: Rational
}

const createUnit = (code: string, dimension: Dimension, system: UnitSystem, toBase: Rational): Unit => ({
  code,
  dimension,
  system,
  toBase,
})

// 1 US gallon is 231 cubic inches and 1 inch is 2.54 cm, so 231 * 16.387064 mL.
const gallonMl = createRational(3785411784n, 1_000_000n)
const poundG = createRational(45359237n, 100_000n)
const divideIntoParts = (whole: Rational, by: bigint) => divide(whole, createRational(by))

export const Gallon = createUnit('gal', 'volume', 'us', gallonMl)
export const Quart = createUnit('qt', 'volume', 'us', divideIntoParts(gallonMl, 4n))
export const Pint = createUnit('pt', 'volume', 'us', divideIntoParts(gallonMl, 8n))
export const Cup = createUnit('cup', 'volume', 'us', divideIntoParts(gallonMl, 16n))
export const FluidOunce = createUnit('floz', 'volume', 'us', divideIntoParts(gallonMl, 128n))
export const Tablespoon = createUnit('tbsp', 'volume', 'us', divideIntoParts(gallonMl, 256n))
export const Teaspoon = createUnit('tsp', 'volume', 'us', divideIntoParts(gallonMl, 768n))
export const UsLegalCup = createUnit('cup-us-legal', 'volume', 'us', createRational(240n))

export const Milliliter = createUnit('ml', 'volume', 'metric', createRational(1n))
export const Liter = createUnit('l', 'volume', 'metric', createRational(1000n))
export const MetricCup = createUnit('cup-metric', 'volume', 'metric', createRational(250n))

export const Gram = createUnit('g', 'mass', 'metric', createRational(1n))
export const Kilogram = createUnit('kg', 'mass', 'metric', createRational(1000n))
export const Ounce = createUnit('oz', 'mass', 'us', divideIntoParts(poundG, 16n))
export const Pound = createUnit('lb', 'mass', 'us', poundG)

export const allUnits: readonly Unit[] = [
  Teaspoon, Tablespoon, FluidOunce, Cup, Pint, Quart, Gallon, UsLegalCup,
  Milliliter, Liter, MetricCup,
  Gram, Kilogram, Ounce, Pound,
]

export const findUnit = (code: string): Unit | undefined => allUnits.find((u) => u.code === code)
