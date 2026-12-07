import { type Ratio, ZERO, compare, divide, multiply, sign } from './rational'
import type { Unit } from './units'

export type QuantityKind = 'exact' | 'range' | 'approximate' | 'toTaste'

export interface Quantity {
  readonly kind: QuantityKind
  readonly lo: Ratio
  readonly hi?: Ratio
  /** Absent for a count. */
  readonly unit?: Unit
}

function nonNegative(amount: Ratio): Ratio {
  if (sign(amount) < 0) {
    throw new RangeError('A quantity cannot be negative.')
  }
  return amount
}

export const exact = (amount: Ratio, unit?: Unit): Quantity => ({ kind: 'exact', lo: nonNegative(amount), unit })

export const approximate = (amount: Ratio, unit?: Unit): Quantity => ({
  kind: 'approximate',
  lo: nonNegative(amount),
  unit,
})

export function range(lo: Ratio, hi: Ratio, unit?: Unit): Quantity {
  nonNegative(lo)
  if (compare(hi, lo) < 0) {
    throw new RangeError('The high end of a range cannot be below its low end.')
  }
  return { kind: 'range', lo, hi, unit }
}

export const toTaste = (): Quantity => ({ kind: 'toTaste', lo: ZERO })

export function scale(quantity: Quantity, factor: Ratio): Quantity {
  nonNegative(factor)
  if (quantity.kind === 'toTaste') {
    return quantity
  }
  return { ...quantity, lo: multiply(quantity.lo, factor), hi: quantity.hi && multiply(quantity.hi, factor) }
}

export function convertTo(quantity: Quantity, target: Unit): Quantity {
  if (quantity.kind === 'toTaste') {
    throw new Error('A to-taste quantity has no amount to convert.')
  }
  const { unit } = quantity
  if (!unit) {
    throw new Error(`A quantity without a unit cannot be converted to ${target.code}.`)
  }
  if (unit.dimension !== target.dimension) {
    throw new Error(
      `Cannot convert ${unit.dimension} (${unit.code}) to ${target.dimension} (${target.code}) without a density.`,
    )
  }
  const factor = divide(unit.toBase, target.toBase)
  return { ...quantity, lo: multiply(quantity.lo, factor), hi: quantity.hi && multiply(quantity.hi, factor), unit: target }
}
