export interface Ratio {
  readonly n: bigint
  readonly d: bigint
}

const gcd = (a: bigint, b: bigint): bigint => {
  let x = a < 0n ? -a : a
  let y = b < 0n ? -b : b
  while (y !== 0n) {
    ;[x, y] = [y, x % y]
  }
  return x
}

export function ratio(numerator: bigint, denominator: bigint = 1n): Ratio {
  if (denominator === 0n) {
    throw new RangeError('A ratio cannot have a zero denominator.')
  }
  const sign = denominator < 0n ? -1n : 1n
  const divisor = gcd(numerator, denominator) || 1n
  return { n: (sign * numerator) / divisor, d: (sign * denominator) / divisor }
}

export const ZERO = ratio(0n)
export const ONE = ratio(1n)

export const add = (a: Ratio, b: Ratio) => ratio(a.n * b.d + b.n * a.d, a.d * b.d)
export const subtract = (a: Ratio, b: Ratio) => ratio(a.n * b.d - b.n * a.d, a.d * b.d)
export const multiply = (a: Ratio, b: Ratio) => ratio(a.n * b.n, a.d * b.d)

export function divide(a: Ratio, b: Ratio): Ratio {
  if (b.n === 0n) {
    throw new RangeError('Division by zero.')
  }
  return ratio(a.n * b.d, a.d * b.n)
}

export const compare = (a: Ratio, b: Ratio): number => {
  const difference = a.n * b.d - b.n * a.d
  return difference < 0n ? -1 : difference > 0n ? 1 : 0
}

export const equals = (a: Ratio, b: Ratio) => compare(a, b) === 0
export const sign = (a: Ratio) => (a.n < 0n ? -1 : a.n > 0n ? 1 : 0)
export const isInteger = (a: Ratio) => a.d === 1n

export function floor(a: Ratio): bigint {
  const quotient = a.n / a.d
  return a.n % a.d < 0n ? quotient - 1n : quotient
}

export const ratioToString = (a: Ratio) => (a.d === 1n ? `${a.n}` : `${a.n}/${a.d}`)

const HALF = ratio(1n, 2n)

/** The multiple of `step` nearest the value; halfway rounds up. */
export const nearestMultiple = (value: Ratio, step: Ratio): Ratio =>
  multiply(ratio(floor(add(divide(value, step), HALF))), step)

export const isMultipleOf = (value: Ratio, step: Ratio) => isInteger(divide(value, step))
