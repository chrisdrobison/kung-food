import type { LineFit } from '@/api'

/** What the pantry says a recipe needs: the foods to buy, and how many lines the food list does not know. */
export interface FitFacts {
  missing: readonly string[]
  unrecognised: number | string
}

const lower = (name: string) => name.toLowerCase()

export function fitWords({ missing, unrecognised: unknown }: FitFacts): string {
  const unrecognised = Number(unknown)
  const buy =
    missing.length === 0 ? '' : missing.length <= 2 ? `Buy ${missing.map(lower).join(' and ')}` : `${missing.length} to buy`
  const check = unrecognised > 0 ? `${unrecognised} to check` : ''
  return [buy, check].filter(Boolean).join(' · ') || 'Nothing to buy'
}

/** The recipes with the fewest things to buy first, each group in the order it came; a recipe with no fit goes last. */
export function fewestToBuy<T>(items: readonly T[], fitOf: (item: T) => FitFacts | undefined): T[] {
  const cost = (item: T) => {
    const fit = fitOf(item)
    return fit ? fit.missing.length + Number(fit.unrecognised) : Number.POSITIVE_INFINITY
  }
  return items
    .map((item, at) => ({ item, at, cost: cost(item) }))
    .sort((a, b) => (a.cost === b.cost ? a.at - b.at : a.cost < b.cost ? -1 : 1))
    .map((entry) => entry.item)
}

/** What the list says of the recipes shown; empty when none of them has a fit. */
export function fitStatus(fits: readonly (FitFacts | undefined)[]): string {
  const known = fits.filter((fit): fit is FitFacts => fit !== undefined)
  if (known.length === 0) return ''
  const nothing = known.filter((fit) => fit.missing.length + Number(fit.unrecognised) === 0).length
  if (nothing === 0) return 'Every recipe needs something from the store.'
  return nothing === 1 ? '1 recipe needs nothing from the store.' : `${nothing} recipes need nothing from the store.`
}

/** Whether a line starts ticked on the shopping list. A line the answer does not have, such as one just added to the recipe, does. */
export const startsTicked = (fit: LineFit | undefined) => fit !== 'OnHand' && fit !== 'Staple'
