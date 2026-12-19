import { type Ratio, anchorOffer, panFactor } from '@/kitchen'
import { readPan } from './panReader'
import { withinLimits } from './scaleFromIngredient'

export type PanResult =
  | { kind: 'idle' }
  | { kind: 'invalid' }
  | { kind: 'outOfRange' }
  | { kind: 'ready'; factor: Ratio; offer: Ratio | null }

/** What two typed pans make of a recipe: nothing typed in yours yet, a pan that does not read, a factor past 100 times or a hundredth, or the factor and the multiplier to offer. */
export function panResult(recipeText: string, yoursText: string): PanResult {
  const recipe = readPan(recipeText)
  if (yoursText.trim() === '') return recipe || recipeText.trim() === '' ? { kind: 'idle' } : { kind: 'invalid' }
  const yours = readPan(yoursText)
  const factor = recipe && yours && panFactor(recipe, yours)
  if (!factor) return { kind: 'invalid' }
  if (!withinLimits(factor)) return { kind: 'outOfRange' }
  return { kind: 'ready', factor, offer: anchorOffer(factor) }
}
