import type { LineFit } from '@/api'
import { toDayNumber } from '@/features/cookLog/cookLog'
import { getWeekday } from './pantryUseBy'

/** What the pantry says a recipe needs: the foods to buy, those with a substitute, how many lines the food list does not know, and the foods due soon, soonest first. */
export interface FitFacts {
  missing: readonly string[]
  substituted: readonly string[]
  unrecognised: number | string
  useSoon: readonly { name: string; useBy: string }[]
}

const toLowerCaseName = (name: string) => name.toLowerCase()

export function formatFitWords({ missing, substituted, unrecognised: unknown }: Pick<FitFacts, 'missing' | 'substituted' | 'unrecognised'>): string {
  const unrecognised = Number(unknown)
  const buy =
    missing.length > 0
      ? missing.length <= 2
        ? `Buy ${missing.map(toLowerCaseName).join(' and ')}`
        : `${missing.length} to buy`
      : unrecognised === 0
        ? 'Nothing to buy'
        : ''
  const substitute = substituted.length === 0 ? '' : `${substituted.length} ${substituted.length === 1 ? 'substitute' : 'substitutes'}`
  const check = unrecognised > 0 ? `${unrecognised} to check` : ''
  return [buy, substitute, check].filter(Boolean).join(' · ')
}

/** The words naming the similar foods of a line to buy, in lower case; empty when there are none. */
export const formatSimilarFoods = (similar: readonly string[]): string => (similar.length === 0 ? '' : `Similar: ${similar.map(toLowerCaseName).join(' and ')}`)

/** What a model suggested for a line: "Try yogurt." with the foods in lower case, then its sentence when it passed the server's guards. */
export function formatSuggestion(foods: readonly string[], sentence: string | null): string {
  const names = foods.map(toLowerCaseName)
  const list = names.length > 1 ? `${names.slice(0, -1).join(', ')} and ${names[names.length - 1]}` : (names[0] ?? '')
  return [`Try ${list}.`, sentence].filter(Boolean).join(' ')
}

/** The words for the soonest food of a recipe that is due soon, on a line of their own; empty when none is. */
export function formatUseSoonWords({ useSoon }: Pick<FitFacts, 'useSoon'>, today: string): string {
  const [soonest] = useSoon
  if (!soonest) return ''
  const days = toDayNumber(soonest.useBy) - toDayNumber(today)
  const food = toLowerCaseName(soonest.name)
  const when = days <= 0 ? `Use ${food} today` : days === 1 ? `Use ${food} by tomorrow` : `Use ${food} by ${getWeekday(soonest.useBy)}`
  return useSoon.length > 1 ? `${when} and ${useSoon.length - 1} more soon` : when
}

/** How many things the store trip has for this recipe: foods to buy and lines to check. */
export const countToBuy = (fit: FitFacts) => fit.missing.length + Number(fit.unrecognised)

/** The recipes with the fewest things to buy first, then the fewest substitutes, each group in the order it came; a recipe with no fit goes last. */
export function sortByFewestToBuy<T>(items: readonly T[], fitOf: (item: T) => FitFacts | undefined): T[] {
  const computeCost = (item: T) => {
    const fit = fitOf(item)
    return fit ? [countToBuy(fit), fit.substituted.length] : [Number.POSITIVE_INFINITY, 0]
  }
  return items
    .map((item, at) => ({ item, at, cost: computeCost(item) }))
    .sort((a, b) => a.cost[0]! - b.cost[0]! || a.cost[1]! - b.cost[1]! || a.at - b.at)
    .map((entry) => entry.item)
}

const getSoonestDate = (fit: FitFacts | undefined) => (fit?.useSoon[0] ? toDayNumber(fit.useSoon[0].useBy) : Number.POSITIVE_INFINITY)

/**
 * The recipes whose food is due soonest first, then those with more foods due soon, then as "fewest to buy" orders them; recipes with
 * no food due soon come after, ordered the same way.
 */
export function sortBySoonestExpiry<T>(items: readonly T[], fitOf: (item: T) => FitFacts | undefined): T[] {
  const buildSortKey = (item: T) => [getSoonestDate(fitOf(item)), -(fitOf(item)?.useSoon.length ?? 0)]
  return sortByFewestToBuy(items, fitOf)
    .map((item) => ({ item, key: buildSortKey(item) }))
    .sort((a, b) => (a.key[0] === b.key[0] ? a.key[1]! - b.key[1]! : a.key[0]! < b.key[0]! ? -1 : 1))
    .map((entry) => entry.item)
}

/** What the list says of the recipes shown, in "Use soon" order; empty when none of them has a fit. */
export function formatUseSoonStatus(fits: readonly (FitFacts | undefined)[]): string {
  const known = fits.filter((fit): fit is FitFacts => fit !== undefined)
  if (known.length === 0) return ''
  const using = known.filter((fit) => fit.useSoon.length > 0).length
  if (using === 0) return 'No recipe uses food due in the next 7 days.'
  return `${using} ${using === 1 ? 'recipe uses' : 'recipes use'} food due in the next 7 days.`
}

/** What the list says of the recipes shown; empty when none of them has a fit. */
export function formatFitStatus(fits: readonly (FitFacts | undefined)[]): string {
  const known = fits.filter((fit): fit is FitFacts => fit !== undefined)
  if (known.length === 0) return ''
  const nothing = known.filter((fit) => countToBuy(fit) === 0)
  if (nothing.length === 0) return 'Every recipe needs something from the store.'
  const substitutes = nothing.filter((fit) => fit.substituted.length > 0).length
  if (nothing.length === 1) return `1 recipe needs nothing from the store${substitutes === 1 ? ', with a substitute' : ''}.`
  const base = `${nothing.length} recipes need nothing from the store`
  if (substitutes === 0) return `${base}.`
  return `${base}, ${substitutes} of them with ${substitutes === 1 ? 'a substitute' : 'substitutes'}.`
}

/** Whether a line starts ticked on the shopping list. A line the answer does not have, such as one just added to the recipe, does. */
export const startsTicked = (fit: LineFit | undefined) => fit !== 'OnHand' && fit !== 'Substitute' && fit !== 'Staple'

/** The sentence naming the foods to buy for a recipe: up to three by name, the rest counted; empty when there are none. */
export function formatNotInHouse(missing: readonly string[]): string {
  if (missing.length === 0) return ''
  const names = missing.slice(0, 3).map(toLowerCaseName)
  if (missing.length > 3) return `Not in the house: ${names.join(', ')} and ${missing.length - 3} more.`
  const last = names.pop()!
  return `Not in the house: ${names.length > 0 ? `${names.join(', ')} and ${last}` : last}.`
}
