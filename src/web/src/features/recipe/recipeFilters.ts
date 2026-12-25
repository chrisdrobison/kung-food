import type { RecipeListItem } from '@/api'
import { parseCookbookIdFromAddress } from '@/features/cookbook/cookbookFilter'
import type { FitFacts } from '@/features/pantry/pantryFit'
import { buildTagKey, hasEveryTag, parseTagsFromAddress } from './tags'

export type TimeLimit = 30 | 60
export type ListOrder = 'pantry' | 'expiring'

/** What the recipe list is narrowed by, apart from the search. */
export interface RecipeFilters {
  /** Eater ids; a recipe must be liked by all of them. */
  liked: readonly string[]
  time: TimeLimit | null
  makeNow: boolean
  neverCooked: boolean
  cookbook: string | null
  tags: readonly string[]
}

export type Fits = ReadonlyMap<string, FitFacts> | null

export const noFilters: RecipeFilters = { liked: [], time: null, makeNow: false, neverCooked: false, cookbook: null, tags: [] }

const eaterId = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

/** The filters the address asks for; anything it does not know is left out. */
export function parseFiltersFromAddress(query: Readonly<Record<string, unknown>>): RecipeFilters {
  const liked = [query.liked].flat().filter((value): value is string => typeof value === 'string' && eaterId.test(value))
  return {
    liked: [...new Set(liked.map((id) => id.toLowerCase()))],
    time: query.time === '30' ? 30 : query.time === '60' ? 60 : null,
    makeNow: query.make === 'now',
    neverCooked: query.cooked === 'never',
    cookbook: parseCookbookIdFromAddress(query.cookbook),
    tags: parseTagsFromAddress(query.tag),
  }
}

export const parseOrderFromAddress = (sort: unknown): ListOrder | null => (sort === 'pantry' || sort === 'expiring' ? sort : null)

/** The address parameters of the filters; undefined for one that is off, which takes it out of the address. */
export const buildFilterQuery = ({ liked, time, makeNow, neverCooked, cookbook, tags }: RecipeFilters) => ({
  liked: liked.length > 0 ? [...liked] : undefined,
  time: time === null ? undefined : String(time),
  make: makeNow ? 'now' : undefined,
  cooked: neverCooked ? 'never' : undefined,
  cookbook: cookbook ?? undefined,
  tag: tags.length > 0 ? [...tags] : undefined,
})

export const countFiltersOn = ({ liked, time, makeNow, neverCooked, cookbook, tags }: RecipeFilters) =>
  liked.length + tags.length + [time, makeNow, neverCooked, cookbook].filter(Boolean).length

/** Nothing to buy and nothing to check; a substitute is allowed. */
export const canMakeNow = (fit: FitFacts | undefined) => !!fit && fit.missing.length === 0 && Number(fit.unrecognised) === 0

export const hasEverything = (fit: FitFacts | undefined) => canMakeNow(fit) && fit!.substituted.length === 0

const isLikedBy = (recipe: RecipeListItem, id: string) =>
  (recipe.verdicts ?? []).some((verdict) => verdict.eaterId === id && (verdict.verdict === 'Loved' || verdict.verdict === 'Liked'))

/** Whether a recipe passes every filter. With no fits, "can make now" is not applied. */
export function passesFilters(recipe: RecipeListItem, filters: RecipeFilters, fits: Fits): boolean {
  if (!filters.liked.every((id) => isLikedBy(recipe, id))) return false
  if (filters.time !== null && !(recipe.totalMinutes != null && Number(recipe.totalMinutes) <= filters.time)) return false
  if (filters.makeNow && fits && !canMakeNow(fits.get(recipe.id))) return false
  if (filters.neverCooked && recipe.lastCookedOn) return false
  if (filters.cookbook && !recipe.cookbookIds?.includes(filters.cookbook)) return false
  return hasEveryTag(recipe.tags, filters.tags.map(buildTagKey))
}

export const filterRecipes = (recipes: readonly RecipeListItem[], filters: RecipeFilters, fits: Fits) =>
  recipes.filter((recipe) => passesFilters(recipe, filters, fits))

/** How many recipes each cookbook would show in place of the chosen one. A cookbook that would show none is not listed. */
export function countByCookbook(recipes: readonly RecipeListItem[], filters: RecipeFilters, fits: Fits): Map<string, number> {
  const counts = new Map<string, number>()
  for (const recipe of filterRecipes(recipes, { ...filters, cookbook: null }, fits))
    for (const id of recipe.cookbookIds ?? []) counts.set(id, (counts.get(id) ?? 0) + 1)
  return counts
}

/** How many recipes each tag would show on top of what is chosen, by tag key. */
export function countByTag(recipes: readonly RecipeListItem[], filters: RecipeFilters, fits: Fits, labels: readonly string[]): Map<string, number> {
  const counts = new Map(labels.map((label) => [buildTagKey(label), 0]))
  const keys = new Map<string, string>()
  const findKey = (label: string) => {
    const key = keys.get(label) ?? buildTagKey(label)
    keys.set(label, key)
    return key
  }
  for (const recipe of filterRecipes(recipes, filters, fits))
    for (const key of new Set((recipe.tags ?? []).map(findKey))) if (counts.has(key)) counts.set(key, counts.get(key)! + 1)
  return counts
}
