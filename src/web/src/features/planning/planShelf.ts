import type { RecipeListItem } from '@/api'
import { countToBuy, type FitFacts } from '@/features/pantry/pantryFit'
import { hasEverything, type Fits } from '@/features/recipe/recipeFilters'

export type ShelfChip = 'all' | 'have' | 'quick'

const shelfLimit = 24
const quickMinutes = 30

/** Whether somebody's latest verdict on the recipe refuses it. */
const isRefused = (recipe: RecipeListItem) => (recipe.verdicts ?? []).some((verdict) => verdict.verdict === 'Refused')

function matchesChip(recipe: RecipeListItem, chip: ShelfChip, fits: Fits) {
  if (chip === 'have') return hasEverything(fits?.get(recipe.id))
  if (chip === 'quick') return recipe.totalMinutes != null && Number(recipe.totalMinutes) <= quickMinutes
  return true
}

/** The recipes the open week does not hold: refused ones last, then the fewest things to buy, then the longest since cooked, never cooked first. */
export function listShelf(recipes: readonly RecipeListItem[], planned: ReadonlySet<string>, fits: Fits, chip: ShelfChip): RecipeListItem[] {
  const countNeeded = (recipe: RecipeListItem) => {
    const fit = fits?.get(recipe.id)
    return fit ? countToBuy(fit) : Number.MAX_SAFE_INTEGER
  }
  return recipes
    .filter((recipe) => !planned.has(recipe.id) && matchesChip(recipe, chip, fits))
    .sort(
      (a, b) =>
        Number(isRefused(a)) - Number(isRefused(b)) ||
        countNeeded(a) - countNeeded(b) ||
        (a.lastCookedOn ?? '').localeCompare(b.lastCookedOn ?? ''),
    )
    .slice(0, shelfLimit)
}

/** "1 to buy", "1 to check", "Have it all" or "1 substitute"; null when the pantry says nothing of the recipe. */
export function describeShelfFit(fit: FitFacts | undefined): { words: string; haveAll: boolean } | null {
  if (!fit) return null
  if (hasEverything(fit)) return { words: 'Have it all', haveAll: true }
  const substitutes = fit.substituted.length
  const words =
    fit.missing.length > 0
      ? `${fit.missing.length} to buy`
      : Number(fit.unrecognised) > 0
        ? `${Number(fit.unrecognised)} to check`
        : `${substitutes} ${substitutes === 1 ? 'substitute' : 'substitutes'}`
  return { words, haveAll: false }
}
