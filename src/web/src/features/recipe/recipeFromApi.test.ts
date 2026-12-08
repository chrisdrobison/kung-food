import { describe, expect, it } from 'vitest'
import { frac, line, soup } from '@/test/recipeFakes'
import { fixtureRowFor } from '@/test/kitchenFixtures'
import type { UnitSystem } from '@/kitchen'
import { recipeFromApi } from './recipeFromApi'
import { type Ingredient, ingredientAmount, ingredientLabel, parseScale } from './recipeView'

const only = (over: Parameters<typeof line>[1]) => recipeFromApi({
  ...soup,
  ingredientGroups: [{ id: 'g', name: null, lines: [line('x', over)] }],
}).groups[0]!.ingredients[0]!

const amount = (ingredient: Ingredient, scale = '1', view: UnitSystem = 'us') =>
  ingredientAmount(ingredient, parseScale(scale), view)

describe('mapping a recipe from the API', () => {
  const recipe = recipeFromApi(soup)

  it('keeps the groups, lines and steps in the order given', () => {
    expect(recipe.groups.map((g) => g.title)).toEqual(['Soup', 'Finish'])
    expect(recipe.groups[0]!.ingredients.map((i) => i.id)).toEqual(['flour', 'garlic', 'chilli', 'salt', 'loose'])
    expect(recipe.stepGroups.map((g) => g.steps.map((s) => s.text))).toEqual([
      ['Warm the oil.', 'Add the lentils.'],
      ['Serve hot.'],
    ])
    expect(recipe.stepGroups[1]!.title).toBeNull()
  })

  it('reads 1/3 as the exact fraction, not a float', () => {
    const flour = recipe.groups[0]!.ingredients[0]!
    expect(flour.quantity).toMatchObject({ kind: 'exact', lo: { n: 1n, d: 3n }, unit: { code: 'cup' } })
    expect(amount(flour, '3')).toBe('1 cup')
  })

  it('reads a unitless quantity as a count and a quantityTo as a range', () => {
    const [, garlic, chilli] = recipe.groups[0]!.ingredients
    expect(garlic!.quantity).toMatchObject({ kind: 'exact', lo: { n: 4n, d: 1n }, unit: undefined })
    expect(chilli!.quantity).toMatchObject({ kind: 'range', lo: { n: 1n, d: 2n }, hi: { n: 1n, d: 1n }, unit: { code: 'tsp' } })
  })

  it('accepts fractions sent as strings', () => {
    const big = only({ quantity: { numerator: '9007199254740993', denominator: '3' }, food: 'rice', unit: 'g' })
    expect(big.quantity).toMatchObject({ lo: { n: 3002399751580331n, d: 1n } })
  })

  it('gives a line with no quantity no amount and its food and note as the label', () => {
    const salt = recipe.groups[0]!.ingredients[3]!
    expect(salt.quantity).toBeNull()
    expect(amount(salt)).toBe('')
    expect(ingredientLabel(salt)).toBe('salt, to taste')
  })

  it('shows the original text for a line with nothing structured', () => {
    const loose = recipe.groups[0]!.ingredients[4]!
    expect(amount(loose)).toBe('')
    expect(ingredientLabel(loose)).toBe('a handful of parsley, torn')
  })

  it('shows the original text, with no amount, for a quantity without a food or with a unit we do not know', () => {
    const noFood = only({ text: '2 cups of something', quantity: frac(2), unit: 'cup' })
    expect([amount(noFood), ingredientLabel(noFood)]).toEqual(['', '2 cups of something'])
    const odd = only({ text: 'a dash', quantity: frac(1), unit: 'dash', food: 'bitters' })
    expect(odd.quantity).toBeNull()
  })

  it('does not throw on a fraction it cannot read', () => {
    expect(only({ quantity: frac(1, 0), food: 'x' }).quantity).toBeNull()
    expect(only({ quantity: frac(2), quantityTo: frac(1), unit: 'g', food: 'x' }).quantity).toBeNull()
  })
})

describe('the amounts shown', () => {
  const ingredients = recipeFromApi(soup).groups.flatMap((g) => g.ingredients)

  it.each<[string, UnitSystem]>([
    ['1', 'us'],
    ['2', 'us'],
    ['1/2', 'us'],
  ])('at scale %s in the %s view, every quantity a golden fixture row covers shows that row\'s text', (scale, view) => {
    let pinned = 0
    for (const ingredient of ingredients) {
      if (!ingredient.quantity) continue
      const row = fixtureRowFor(ingredient.quantity, undefined, parseScale(scale), view)
      if (!row) continue
      pinned++
      expect(amount(ingredient, scale, view), ingredient.id).toBe(row.expect.text)
    }
    expect(pinned).toBeGreaterThanOrEqual(1)
  })

  it('shows 1/3 cup as a fraction and a range as a range', () => {
    expect(amount(ingredients[0]!)).toBe('⅓ cup')
    expect(amount(ingredients[2]!)).toBe('½ to 1 tsp')
  })
})
