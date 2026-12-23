import type { Fraction } from '@/api'

/** The server takes no part of a scale above this. */
const largestScalePart = 1_000_000

const writeHalves = (halves: number): Fraction => (halves % 2 === 0 ? { numerator: halves / 2, denominator: 1 } : { numerator: halves, denominator: 2 })

/** The next of ½, 1, 1½, 2, 3, 4 and on above or below a scale; null when there is none. */
export function stepScale(scale: Fraction, direction: 1 | -1): Fraction | null {
  const value = Number(scale.numerator) / Number(scale.denominator)
  if (direction > 0) {
    if (value < 2) return writeHalves(Math.floor(value * 2) + 1)
    const next = Math.floor(value) + 1
    return next > largestScalePart ? null : { numerator: next, denominator: 1 }
  }
  if (value <= 0.5) return null
  if (value > 2) return { numerator: Math.ceil(value) - 1, denominator: 1 }
  return writeHalves(Math.max(1, Math.ceil(value * 2) - 1))
}
