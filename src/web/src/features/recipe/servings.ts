import {
  type Rational,
  compare,
  displayQuantity,
  equals,
  createExactQuantity,
  floor,
  isInteger,
  multiply,
  createRational,
  ratioToString,
  renderDisplayed,
  scaleYield,
  formatYield,
} from '@/kitchen'
import type { Recipe, RecipeYield } from './recipeModel'

/** "45 min", "1 hr 30 min", "2 hr". */
export function formatMinutes(minutes: number): string {
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  if (hours === 0) return `${rest} min`
  return rest === 0 ? `${hours} hr` : `${hours} hr ${rest} min`
}

export interface TimeFact {
  key: 'prep' | 'cook' | 'total'
  label: string
  minutes: number
  /** The total is prep plus cook, shown because the recipe gives no total. It is never stored. */
  derived?: boolean
}

export function listTimeFacts(recipe: Pick<Recipe, 'prepMinutes' | 'cookMinutes' | 'totalMinutes'>): TimeFact[] {
  const facts: TimeFact[] = []
  if (recipe.prepMinutes !== undefined) facts.push({ key: 'prep', label: 'Prep', minutes: recipe.prepMinutes })
  if (recipe.cookMinutes !== undefined) facts.push({ key: 'cook', label: 'Cook', minutes: recipe.cookMinutes })
  if (recipe.totalMinutes !== undefined) facts.push({ key: 'total', label: 'Total', minutes: recipe.totalMinutes })
  else if (recipe.prepMinutes !== undefined && recipe.cookMinutes !== undefined)
    facts.push({ key: 'total', label: 'Total', minutes: recipe.prepMinutes + recipe.cookMinutes, derived: true })
  return facts
}

/** The amount that scaling by servings starts from: the low end of the yield, when it has one. */
export const getServingsBase = (recipeYield: RecipeYield | undefined): Rational | null => recipeYield?.amount ?? null

const capitaliseFirstLetter = (text: string) => text.charAt(0).toUpperCase() + text.slice(1)

/** What the servings field is called: the yield's unit, or "Servings" when it has none. */
export const getServingsLabel = (recipeYield: RecipeYield) => (recipeYield.unit ? capitaliseFirstLetter(recipeYield.unit) : 'Servings')

/** What is counted, as shown after the number: "servings", "cookies", or "serving" for one. */
export function getServingsUnit(recipeYield: RecipeYield, servings: Rational): string {
  const unit = recipeYield.unit || 'servings'
  return unit === 'servings' && equals(servings, createRational(1n)) ? 'serving' : unit
}

/** The yield for the facts row at a scale, when the servings field does not say it all: a range, or words with no amount. */
export function buildYieldFact(recipeYield: RecipeYield, factor: Rational): { label: string; text: string } | null {
  if (!recipeYield.amount) return { label: 'Yield', text: recipeYield.unit ?? '' }
  if (!recipeYield.amountTo) return null
  const amount = formatYield(scaleYield(recipeYield.amount, recipeYield.amountTo, factor))
  return recipeYield.unit ? { label: 'Yield', text: `${amount} ${recipeYield.unit}` } : { label: 'Servings', text: amount }
}

/** The servings a factor gives: the yield's amount times the factor. */
export const computeServings = (base: Rational, factor: Rational) => multiply(base, factor)

const toDisplayedCount = (amount: Rational) => displayQuantity(createExactQuantity(amount), 'us').low!

/** The number the stepper shows: whole or half servings, as counts are rounded for display. */
export function formatServingsInput(servings: Rational): string {
  const shown = toDisplayedCount(servings).terms[0]!.amount
  return isInteger(shown) ? `${shown.n}` : `${floor(shown)}.5`
}

/** Servings typed as a whole or decimal number, at least 1; null for anything else. */
export function readServings(text: string): Rational | null {
  const match = /^\s*(\d{1,6})(?:\.(\d{1,3}))?\s*$/.exec(text)
  if (!match) return null
  const digits = match[2] ?? ''
  const servings = createRational(BigInt(`${match[1]}${digits}`), 10n ** BigInt(digits.length))
  return compare(servings, createRational(1n)) >= 0 ? servings : null
}

/** The next whole number of servings up or down from this many; null when that would be below 1. */
export function stepServings(servings: Rational, direction: 1 | -1): Rational | null {
  const whole = floor(servings)
  if (direction > 0) return createRational(whole + 1n)
  const down = isInteger(servings) ? whole - 1n : whole
  return down >= 1n ? createRational(down) : null
}

/** The factor in words: "1½×", or what it is closest to, with the exact fraction when both its numbers are under 100. */
export function formatFactor(factor: Rational): string {
  const shown = toDisplayedCount(factor)
  const text = renderDisplayed({ kind: 'exact', low: shown, high: null })
  if (shown.isExact) return `${text}×`
  return factor.n < 100n && factor.d < 100n ? `about ${text}× (${ratioToString(factor)})` : `about ${text}×`
}

/** A multiplier as a number of times, with the fraction glyphs a recipe uses: "⅓×", "1½×". */
export function formatMultiplier(multiplier: Rational): string {
  const low = { form: 'measure', terms: [{ amount: multiplier }], isExact: true } as const
  return `${renderDisplayed({ kind: 'exact', low, high: null })}×`
}

/** What cook mode says the recipe makes at a factor: "4 servings", or the factor for a yield with no amount. */
export function describeCookScale(recipeYield: RecipeYield | undefined, factor: Rational): string {
  if (!recipeYield?.amount) return formatFactor(factor)
  const servings = computeServings(recipeYield.amount, factor)
  return `${formatServingsInput(servings)} ${getServingsUnit(recipeYield, servings)}`
}
