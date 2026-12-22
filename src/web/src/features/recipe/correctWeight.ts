import type { Rational } from '@/kitchen'
import type { Ingredient, WeightBasis } from './recipeModel'

const measureWords: Record<string, string> = { floz: 'fl oz', each: '' }

/** What one of the basis measure of the food is called in a sentence: `1 cup sifted flour`, `1 large egg`, `1 clove garlic`, `1 egg`. */
export function formatBasisFood(basis: WeightBasis, foodName: string) {
  const measure = measureWords[basis.measure] ?? basis.measure
  return ['1', measure, basis.preparation, foodName.toLowerCase()].filter(Boolean).join(' ')
}

/** The grams to a tenth of a gram for the input, half up, with no trailing zero: 125, 7.5, 26.7. */
export function formatGramsInput(grams: Rational) {
  const tenths = (grams.n * 20n + grams.d) / (grams.d * 2n)
  const rest = tenths % 10n
  return rest === 0n ? `${tenths / 10n}` : `${tenths / 10n}.${rest}`
}

/** The weight of a line that the member may correct: the line has a weight with its basis and a known food. */
export function isCorrectable(ingredient: Ingredient) {
  return Boolean(ingredient.weight?.basis && ingredient.knownFood)
}
