import { type Rational, divide, multiply, createRational, sign } from './rational'

export type PanUnit = 'in' | 'cm'

/** A pan by its shape and size in one length unit: a round pan's diameter, a square pan's side, or a rectangle's width and length. */
export type Pan =
  | { shape: 'round' | 'square'; size: Rational; unit: PanUnit }
  | { shape: 'rectangle'; width: Rational; length: Rational; unit: PanUnit }

// Off by under one part in ten million; a round pan against a round pan cancels it exactly.
const PI = createRational(355n, 113n)
const CENTIMETRES_PER_INCH = createRational(254n, 100n)

const listSides = (pan: Pan): Rational[] => (pan.shape === 'rectangle' ? [pan.width, pan.length] : [pan.size])

function calculateArea(pan: Pan): Rational {
  const across =
    pan.shape === 'rectangle'
      ? multiply(pan.width, pan.length)
      : pan.shape === 'square'
        ? multiply(pan.size, pan.size)
        : divide(multiply(PI, multiply(pan.size, pan.size)), createRational(4n))
  const length = pan.unit === 'in' ? CENTIMETRES_PER_INCH : createRational(1n)
  return multiply(across, multiply(length, length))
}

/** The area of your pan over the area of the recipe's, exact; null when either has a size of zero or less. */
export function calculatePanFactor(recipe: Pan, yours: Pan): Rational | null {
  if ([...listSides(recipe), ...listSides(yours)].some((side) => sign(side) <= 0)) return null
  return divide(calculateArea(yours), calculateArea(recipe))
}
