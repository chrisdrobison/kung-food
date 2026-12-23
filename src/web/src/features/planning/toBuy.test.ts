import { describe, expect, it } from 'vitest'
import type { RecipeDetail, RecipeLineFitDetail, RecipePantryFitDetail } from '@/api'
import { recipeFromApi } from '@/features/recipe/recipeFromApi'
import { makeFraction, makeLine, soup } from '@/test/recipeFakes'
import { describeToBuy } from './toBuy'

const recipe = recipeFromApi({
  ...soup,
  ingredientGroups: [
    {
      id: 'g',
      name: null,
      lines: [
        makeLine('cream', { quantity: makeFraction(1, 2), unit: 'lb', food: 'Sour cream' }),
        makeLine('beans', { quantity: makeFraction(2), unit: 'cup', food: 'black beans' }),
        makeLine('onion', { food: 'Onion' }),
        makeLine('rice', { food: 'rice' }),
        makeLine('butter', { food: 'butter' }),
        makeLine('odd', { text: 'a splash of something' }),
      ],
    },
  ],
} satisfies RecipeDetail)

const makeLineFit = (lineId: string, fit: RecipeLineFitDetail['fit'], over: Partial<RecipeLineFitDetail> = {}): RecipeLineFitDetail => ({
  lineId,
  fit,
  substitute: null,
  similar: [],
  low: false,
  ...over,
})

const makeFit = (lines: RecipeLineFitDetail[], stocked = true): RecipePantryFitDetail => ({ stocked, missing: [], substituted: [], unrecognised: 0, lines, useSoon: [] })

const fit = makeFit([
  makeLineFit('cream', 'ToBuy'),
  makeLineFit('beans', 'ToBuy'),
  makeLineFit('onion', 'OnHand'),
  makeLineFit('rice', 'Staple', { low: true }),
  makeLineFit('butter', 'Substitute', { substitute: 'Olive oil' }),
  makeLineFit('odd', 'Unrecognised'),
])

describe('what a planned meal needs', () => {
  it('lists what to buy at the planned scale, what is to check, what is there, what is low and what stands in', () => {
    expect(describeToBuy(recipe, fit, { numerator: 2, denominator: 1 })).toEqual({
      rows: [
        { id: 'cream', name: 'Sour cream', amount: expect.any(String) },
        { id: 'beans', name: 'Black beans', amount: expect.any(String) },
      ],
      check: 1,
      have: 'You have onion, rice.',
      low: 'Low: rice.',
      substitutes: ['Use olive oil for the butter.'],
      everything: false,
    })
  })

  it('writes the amounts at the scale', () => {
    const amounts = (numerator: number) => describeToBuy(recipe, fit, { numerator, denominator: 1 })!.rows.map((row) => row.amount)
    expect(amounts(1)).toEqual(['½ lb', '2 cups'])
    expect(amounts(2)).toEqual(['1 lb', '4 cups'])
  })

  it('says you have everything when nothing is to buy or check', () => {
    expect(describeToBuy(recipe, makeFit([makeLineFit('onion', 'OnHand')]), makeFraction(1))).toMatchObject({ rows: [], check: 0, everything: true })
  })

  it('says nothing when the pantry holds nothing', () => {
    expect(describeToBuy(recipe, makeFit([], false), makeFraction(1))).toBeNull()
  })
})
