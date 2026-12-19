import { type Ratio, divide, multiply, ratio, sign } from './rational'

export type PanUnit = 'in' | 'cm'

/** A pan by its shape and size in one length unit: a round pan's diameter, a square pan's side, or a rectangle's width and length. */
export type Pan =
  | { shape: 'round' | 'square'; size: Ratio; unit: PanUnit }
  | { shape: 'rectangle'; width: Ratio; length: Ratio; unit: PanUnit }

// Off by under one part in ten million; a round pan against a round pan cancels it exactly.
const PI = ratio(355n, 113n)
const CENTIMETRES_PER_INCH = ratio(254n, 100n)

const sides = (pan: Pan): Ratio[] => (pan.shape === 'rectangle' ? [pan.width, pan.length] : [pan.size])

function area(pan: Pan): Ratio {
  const across =
    pan.shape === 'rectangle'
      ? multiply(pan.width, pan.length)
      : pan.shape === 'square'
        ? multiply(pan.size, pan.size)
        : divide(multiply(PI, multiply(pan.size, pan.size)), ratio(4n))
  const length = pan.unit === 'in' ? CENTIMETRES_PER_INCH : ratio(1n)
  return multiply(across, multiply(length, length))
}

/** The area of your pan over the area of the recipe's, exact; null when either has a size of zero or less. */
export function panFactor(recipe: Pan, yours: Pan): Ratio | null {
  if ([...sides(recipe), ...sides(yours)].some((side) => sign(side) <= 0)) return null
  return divide(area(yours), area(recipe))
}
