import type { LineFit } from '@/api'

/** What the pantry says a recipe needs: the foods to buy, those with a substitute, and how many lines the food list does not know. */
export interface FitFacts {
  missing: readonly string[]
  substituted: readonly string[]
  unrecognised: number | string
}

const lower = (name: string) => name.toLowerCase()

export function fitWords({ missing, substituted, unrecognised: unknown }: FitFacts): string {
  const unrecognised = Number(unknown)
  const buy =
    missing.length > 0
      ? missing.length <= 2
        ? `Buy ${missing.map(lower).join(' and ')}`
        : `${missing.length} to buy`
      : unrecognised === 0
        ? 'Nothing to buy'
        : ''
  const substitute = substituted.length === 0 ? '' : `${substituted.length} ${substituted.length === 1 ? 'substitute' : 'substitutes'}`
  const check = unrecognised > 0 ? `${unrecognised} to check` : ''
  return [buy, substitute, check].filter(Boolean).join(' · ')
}

const toBuy = (fit: FitFacts) => fit.missing.length + Number(fit.unrecognised)

/** The recipes with the fewest things to buy first, then the fewest substitutes, each group in the order it came; a recipe with no fit goes last. */
export function fewestToBuy<T>(items: readonly T[], fitOf: (item: T) => FitFacts | undefined): T[] {
  const cost = (item: T) => {
    const fit = fitOf(item)
    return fit ? [toBuy(fit), fit.substituted.length] : [Number.POSITIVE_INFINITY, 0]
  }
  return items
    .map((item, at) => ({ item, at, cost: cost(item) }))
    .sort((a, b) => a.cost[0]! - b.cost[0]! || a.cost[1]! - b.cost[1]! || a.at - b.at)
    .map((entry) => entry.item)
}

/** What the list says of the recipes shown; empty when none of them has a fit. */
export function fitStatus(fits: readonly (FitFacts | undefined)[]): string {
  const known = fits.filter((fit): fit is FitFacts => fit !== undefined)
  if (known.length === 0) return ''
  const nothing = known.filter((fit) => toBuy(fit) === 0)
  if (nothing.length === 0) return 'Every recipe needs something from the store.'
  const substitutes = nothing.filter((fit) => fit.substituted.length > 0).length
  if (nothing.length === 1) return `1 recipe needs nothing from the store${substitutes === 1 ? ', with a substitute' : ''}.`
  const base = `${nothing.length} recipes need nothing from the store`
  if (substitutes === 0) return `${base}.`
  return `${base}, ${substitutes} of them with ${substitutes === 1 ? 'a substitute' : 'substitutes'}.`
}

/** Whether a line starts ticked on the shopping list. A line the answer does not have, such as one just added to the recipe, does. */
export const startsTicked = (fit: LineFit | undefined) => fit !== 'OnHand' && fit !== 'Substitute' && fit !== 'Staple'
