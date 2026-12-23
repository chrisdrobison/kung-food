import { describe, expect, it } from 'vitest'
import type { CookLogVerdictKind, RecipeListItem } from '@/api'
import type { FitFacts } from '@/features/pantry/pantryFit'
import { describeShelfFit, listShelf } from './planShelf'

const makeRecipe = (id: string, over: Partial<RecipeListItem> = {}): RecipeListItem => ({ id, title: id, createdAt: '2026-12-01T10:00:00Z', tags: [], ...over })
const makeVerdict = (verdict: CookLogVerdictKind) => ({ eaterId: 'e1', eaterName: 'Robin', verdict, cookedOn: '2026-12-01' })
const makeFit = (missing: number, unrecognised = 0): FitFacts => ({ missing: Array.from({ length: missing }, (_, at) => `food ${at}`), substituted: [], unrecognised, useSoon: [] })
const listIds = (recipes: RecipeListItem[]) => recipes.map((recipe) => recipe.id)
const nothing = new Set<string>()

describe('the recipes on the shelf', () => {
  it('leaves out what the open week holds', () => {
    expect(listIds(listShelf([makeRecipe('dal'), makeRecipe('pie')], new Set(['dal']), null, 'all'))).toEqual(['pie'])
  })

  it('puts a refused recipe last, then the fewest things to buy, then never cooked and the longest since cooked', () => {
    const recipes = [
      makeRecipe('refused', { verdicts: [makeVerdict('Refused')] }),
      makeRecipe('buy two'),
      makeRecipe('cooked lately', { lastCookedOn: '2026-12-10' }),
      makeRecipe('cooked long ago', { lastCookedOn: '2026-01-10' }),
      makeRecipe('never cooked'),
    ]
    const fits = new Map([
      ['refused', makeFit(0)],
      ['buy two', makeFit(1, 1)],
      ['cooked lately', makeFit(1)],
      ['cooked long ago', makeFit(1)],
      ['never cooked', makeFit(1)],
    ])

    expect(listIds(listShelf(recipes, nothing, fits, 'all'))).toEqual(['never cooked', 'cooked long ago', 'cooked lately', 'buy two', 'refused'])
  })

  it('shows 24 at most', () => {
    const many = Array.from({ length: 30 }, (_, at) => makeRecipe(`r${at}`))
    expect(listShelf(many, nothing, null, 'all')).toHaveLength(24)
  })

  it('narrows to what needs nothing bought, or to 30 minutes or less', () => {
    const recipes = [makeRecipe('quick', { totalMinutes: 30 }), makeRecipe('slow', { totalMinutes: 31 }), makeRecipe('untimed')]
    const fits = new Map([
      ['quick', makeFit(1)],
      ['slow', makeFit(0)],
      ['untimed', makeFit(0, 1)],
    ])

    expect(listIds(listShelf(recipes, nothing, fits, 'quick'))).toEqual(['quick'])
    expect(listIds(listShelf(recipes, nothing, fits, 'have'))).toEqual(['slow'])
  })

  it('counts substitutes instead of claiming you have it all', () => {
    const fits = new Map([
      ['substituted', { ...makeFit(0), substituted: ['sour cream'] }],
      ['stocked', makeFit(0)],
    ])

    expect(describeShelfFit(fits.get('substituted'))).toEqual({ words: '1 substitute', haveAll: false })
    expect(describeShelfFit({ ...makeFit(0), substituted: ['sour cream', 'buttermilk'] })?.words).toBe('2 substitutes')
    expect(listIds(listShelf([makeRecipe('substituted'), makeRecipe('stocked')], nothing, fits, 'have'))).toEqual(['stocked'])
  })

  it('says how many to buy, that you have it all, or how many lines to check', () => {
    expect(describeShelfFit(makeFit(2))).toEqual({ words: '2 to buy', haveAll: false })
    expect(describeShelfFit(makeFit(0))).toEqual({ words: 'Have it all', haveAll: true })
    expect(describeShelfFit(makeFit(0, 1))).toEqual({ words: '1 to check', haveAll: false })
    expect(describeShelfFit(undefined)).toBeNull()
  })
})
