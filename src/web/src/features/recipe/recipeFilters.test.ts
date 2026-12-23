import { describe, expect, it } from 'vitest'
import type { RecipeListItem } from '@/api'
import type { FitFacts } from '@/features/pantry/pantryFit'
import {
  buildFilterQuery,
  countByCookbook,
  countByTag,
  countFiltersOn,
  filterRecipes,
  hasEverything,
  noFilters,
  parseFiltersFromAddress,
  parseOrderFromAddress,
  type RecipeFilters,
} from './recipeFilters'

const robin = 'aaaaaaaa-0000-4000-8000-000000000001'
const sam = 'aaaaaaaa-0000-4000-8000-000000000002'
const weeknights = 'bbbbbbbb-0000-4000-8000-000000000001'
const baking = 'bbbbbbbb-0000-4000-8000-000000000002'
const makeRecipe = (id: string, over: Partial<RecipeListItem> = {}): RecipeListItem => ({ id, title: id, createdAt: '2026-12-01T00:00:00Z', tags: [], ...over })
const makeVerdict = (eaterId: string, verdict: 'Loved' | 'Liked' | 'Tolerated' | 'Refused') => ({ eaterId, eaterName: eaterId, verdict, cookedOn: '2026-12-01' })
const makeFit = (over: Partial<FitFacts> = {}): FitFacts => ({ missing: [], substituted: [], unrecognised: 0, useSoon: [], ...over })
const filter = (over: Partial<RecipeFilters>): RecipeFilters => ({ ...noFilters, ...over })
const pick = (recipes: RecipeListItem[], over: Partial<RecipeFilters>, fits: ReadonlyMap<string, FitFacts> | null = null) =>
  filterRecipes(recipes, filter(over), fits).map((recipe) => recipe.id)

describe('reading the filters from the address', () => {
  it('takes every filter', () => {
    expect(
      parseFiltersFromAddress({ liked: [robin, sam], time: '30', make: 'now', cooked: 'never', cookbook: weeknights, tag: ['Soup'] }),
    ).toEqual({ liked: [robin, sam], time: 30, makeNow: true, neverCooked: true, cookbook: weeknights, tags: ['Soup'] })
  })

  it('ignores what it does not know', () => {
    expect(parseFiltersFromAddress({ liked: ['nobody', robin, robin], time: '45', make: 'later', cooked: 'once', cookbook: 'nope' })).toEqual(
      filter({ liked: [robin] }),
    )
  })

  it('reads the order apart from the filters', () => {
    expect([parseOrderFromAddress('pantry'), parseOrderFromAddress('expiring'), parseOrderFromAddress('name'), parseOrderFromAddress(undefined)]).toEqual([
      'pantry',
      'expiring',
      null,
      null,
    ])
  })

  it('writes the filters back as it reads them, leaving out what is off', () => {
    const chosen = filter({ liked: [robin], time: 60, makeNow: true, neverCooked: true, cookbook: baking, tags: ['Soup'] })
    expect(parseFiltersFromAddress({ ...buildFilterQuery(chosen) })).toEqual(chosen)
    expect(Object.values(buildFilterQuery(noFilters)).every((value) => value === undefined)).toBe(true)
  })

  it('counts each person, the time, the pantry, never cooked, the cookbook and each tag', () => {
    expect(countFiltersOn(noFilters)).toBe(0)
    expect(countFiltersOn(filter({ liked: [robin, sam], time: 30, makeNow: true, neverCooked: true, cookbook: baking, tags: ['a', 'b'] }))).toBe(8)
  })
})

describe('whether a recipe passes', () => {
  it('keeps what every chosen person loved or liked', () => {
    const recipes = [
      makeRecipe('both', { verdicts: [makeVerdict(robin, 'Loved'), makeVerdict(sam, 'Liked')] }),
      makeRecipe('one', { verdicts: [makeVerdict(robin, 'Liked'), makeVerdict(sam, 'Tolerated')] }),
      makeRecipe('refused', { verdicts: [makeVerdict(robin, 'Refused')] }),
      makeRecipe('none'),
    ]
    expect(pick(recipes, { liked: [robin] })).toEqual(['both', 'one'])
    expect(pick(recipes, { liked: [robin, sam] })).toEqual(['both'])
  })

  it('keeps at most the chosen time, and leaves out a recipe with none', () => {
    const recipes = [makeRecipe('half', { totalMinutes: 30 }), makeRecipe('over', { totalMinutes: 31 }), makeRecipe('untimed')]
    expect(pick(recipes, { time: 30 })).toEqual(['half'])
    expect(pick(recipes, { time: 60 })).toEqual(['half', 'over'])
  })

  it('keeps only what needs nothing bought or checked for can make now, substitutes allowed', () => {
    const recipes = [makeRecipe('all'), makeRecipe('swap'), makeRecipe('buy'), makeRecipe('check'), makeRecipe('nofit')]
    const fits = new Map([
      ['all', makeFit()],
      ['swap', makeFit({ substituted: ['Yogurt'] })],
      ['buy', makeFit({ missing: ['Leek'] })],
      ['check', makeFit({ unrecognised: 1 })],
    ])
    expect(pick(recipes, { makeNow: true }, fits)).toEqual(['all', 'swap'])
    expect([hasEverything(fits.get('all')), hasEverything(fits.get('swap')), hasEverything(undefined)]).toEqual([true, false, false])
  })

  it('keeps the never cooked, the cookbook and every tag', () => {
    const recipes = [
      makeRecipe('a', { cookbookIds: [weeknights], tags: ['Soup', 'Spicy'] }),
      makeRecipe('b', { tags: ['soup'], lastCookedOn: '2026-12-01' }),
    ]
    expect(pick(recipes, { neverCooked: true })).toEqual(['a'])
    expect(pick(recipes, { cookbook: weeknights })).toEqual(['a'])
    expect(pick(recipes, { tags: ['SOUP'] })).toEqual(['a', 'b'])
    expect(pick(recipes, { tags: ['soup', 'spicy'] })).toEqual(['a'])
  })
})

describe('the counts beside the choices', () => {
  const recipes = [
    makeRecipe('a', { cookbookIds: [weeknights], tags: ['Soup'], totalMinutes: 20 }),
    makeRecipe('b', { cookbookIds: [weeknights, baking], tags: ['Fish'], totalMinutes: 20 }),
    makeRecipe('c', { cookbookIds: [baking], tags: ['Soup'], totalMinutes: 90 }),
  ]

  it('count a cookbook in place of the chosen one, with everything else chosen', () => {
    expect(countByCookbook(recipes, filter({ cookbook: weeknights, time: 30 }), null)).toEqual(
      new Map([
        [weeknights, 2],
        [baking, 1],
      ]),
    )
  })

  it('count a tag on top of what is chosen, naming one that would show none', () => {
    expect(countByTag(recipes, filter({ cookbook: weeknights, tags: ['Soup'] }), null, ['Soup', 'Fish'])).toEqual(
      new Map([
        ['soup', 1],
        ['fish', 0],
      ]),
    )
  })
})
