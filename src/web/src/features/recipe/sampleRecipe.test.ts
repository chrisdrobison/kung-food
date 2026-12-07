import { describe, expect, it } from 'vitest'
import type { UnitSystem } from '@/kitchen'
import { fixtureRowFor } from '@/test/kitchenFixtures'
import { type Ingredient, ingredientAmount, parseScale } from './recipeView'
import { sampleRecipe } from './sampleRecipe'

const rowFor = (ingredient: Ingredient, scale: string, view: UnitSystem) =>
  fixtureRowFor(ingredient.quantity, ingredient.names, parseScale(scale), view)

const ingredients = sampleRecipe.groups.flatMap((group) => group.ingredients)

describe('the sample recipe', () => {
  it('has at least two ingredient groups and a method', () => {
    expect(sampleRecipe.groups.length).toBeGreaterThanOrEqual(2)
    expect(sampleRecipe.method.length).toBeGreaterThan(2)
  })

  it('exercises fractions, a count, a range, a to-taste amount, volume and weight', () => {
    const quantities = ingredients.map((i) => i.quantity)
    expect(quantities.some((q) => q.kind === 'range')).toBe(true)
    expect(quantities.some((q) => q.kind === 'toTaste')).toBe(true)
    expect(quantities.some((q) => q.kind === 'exact' && q.unit === undefined)).toBe(true)
    expect(quantities.some((q) => q.unit?.dimension === 'volume')).toBe(true)
    expect(quantities.some((q) => q.unit?.dimension === 'mass')).toBe(true)
    expect(quantities.some((q) => q.lo.d !== 1n)).toBe(true)
  })

  it.each<[string, UnitSystem]>([
    ['2', 'us'],
    ['2', 'metric'],
    ['1/2', 'us'],
    ['3', 'us'],
    ['1', 'us'],
  ])('at scale %s in the %s view, every quantity a fixture row covers shows that row\'s text', (scale, view) => {
    let pinned = 0
    for (const ingredient of ingredients) {
      const row = rowFor(ingredient, scale, view)
      if (!row) continue
      pinned++
      expect(ingredientAmount(ingredient, parseScale(scale), view), ingredient.name).toBe(row.expect.text)
    }
    expect(pinned).toBeGreaterThanOrEqual(scale === '2' && view === 'us' ? ingredients.length : 3)
  })

  it('at 2x in the US view, has a fixture row behind every ingredient', () => {
    const missing = ingredients.filter((i) => !rowFor(i, '2', 'us')).map((i) => i.name)
    expect(missing).toEqual([])
  })

  it.each(['1/2', '1', '2', '3'])('shows an amount for every ingredient at scale %s in both views', (scale) => {
    for (const view of ['us', 'metric'] as const) {
      for (const ingredient of ingredients) {
        expect(ingredientAmount(ingredient, parseScale(scale), view).length).toBeGreaterThan(0)
      }
    }
  })
})
