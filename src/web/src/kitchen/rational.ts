export interface Rational {
  readonly n: bigint
  readonly d: bigint
}

const computeGcd = (a: bigint, b: bigint): bigint => {
  let x = a < 0n ? -a : a
  let y = b < 0n ? -b : b
  while (y !== 0n) {
    ;[x, y] = [y, x % y]
  }
  return x
}

export function createRational(numerator: bigint, denominator: bigint = 1n): Rational {
  if (denominator === 0n) {
    throw new RangeError('A ratio cannot have a zero denominator.')
  }
  const sign = denominator < 0n ? -1n : 1n
  const divisor = computeGcd(numerator, denominator) || 1n
  return { n: (sign * numerator) / divisor, d: (sign * denominator) / divisor }
}

export const ZERO = createRational(0n)
export const ONE = createRational(1n)

export const add = (a: Rational, b: Rational) => createRational(a.n * b.d + b.n * a.d, a.d * b.d)
export const subtract = (a: Rational, b: Rational) => createRational(a.n * b.d - b.n * a.d, a.d * b.d)
export const multiply = (a: Rational, b: Rational) => createRational(a.n * b.n, a.d * b.d)

export function divide(a: Rational, b: Rational): Rational {
  if (b.n === 0n) {
    throw new RangeError('Division by zero.')
  }
  return createRational(a.n * b.d, a.d * b.n)
}

export const compare = (a: Rational, b: Rational): number => {
  const difference = a.n * b.d - b.n * a.d
  return difference < 0n ? -1 : difference > 0n ? 1 : 0
}

export const equals = (a: Rational, b: Rational) => compare(a, b) === 0
export const sign = (a: Rational) => (a.n < 0n ? -1 : a.n > 0n ? 1 : 0)
export const isInteger = (a: Rational) => a.d === 1n

export function floor(a: Rational): bigint {
  const quotient = a.n / a.d
  return a.n % a.d < 0n ? quotient - 1n : quotient
}

export const ratioToString = (a: Rational) => (a.d === 1n ? `${a.n}` : `${a.n}/${a.d}`)

const HALF = createRational(1n, 2n)

/** The multiple of `step` nearest the value; halfway rounds up. */
export const roundToNearest = (value: Rational, step: Rational): Rational =>
  multiply(createRational(floor(add(divide(value, step), HALF))), step)

export const isMultipleOf = (value: Rational, step: Rational) => isInteger(divide(value, step))
