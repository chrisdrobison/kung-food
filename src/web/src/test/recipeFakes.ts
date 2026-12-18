import type { Fraction, IngredientLineDetail, RecipeDetail } from '@/api'

export const householdId = '11111111-0000-4000-8000-000000000001'
export const soupId = '22222222-0000-4000-8000-000000000001'

export const frac = (numerator: number, denominator = 1): Fraction => ({ numerator, denominator })

export const line = (id: string, over: Partial<IngredientLineDetail> = {}): IngredientLineDetail => ({
  id,
  text: id,
  quantity: null,
  unit: null,
  food: null,
  note: null,
  quantityTo: null,
  ...over,
})

export const soup: RecipeDetail = {
  id: soupId,
  title: 'Lentil soup',
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: '2026-12-01T10:00:00Z',
  version: 1,
  ingredientGroups: [
    {
      id: 'g1',
      name: 'Soup',
      lines: [
        line('flour', { text: '1/3 cup flour', quantity: frac(1, 3), unit: 'cup', food: 'flour', note: 'sifted' }),
        line('garlic', { text: '4 garlic', quantity: frac(4), food: 'garlic' }),
        line('chilli', { text: '1/2 to 1 tsp chilli', quantity: frac(1, 2), quantityTo: frac(1), unit: 'tsp', food: 'chilli flakes' }),
        line('salt', { text: 'salt to taste', food: 'salt', note: 'to taste' }),
        line('loose', { text: 'a handful of parsley, torn' }),
      ],
    },
    { id: 'g2', name: 'Finish', lines: [line('oil', { text: '1 tbsp oil', quantity: frac(1), unit: 'tbsp', food: 'olive oil' })] },
  ],
  stepGroups: [
    { id: 's1', name: 'Cook', steps: [{ id: 'a', text: 'Warm the oil.', links: [] }, { id: 'b', text: 'Add the lentils.', links: [] }] },
    { id: 's2', name: null, steps: [{ id: 'c', text: 'Serve hot.', links: [] }] },
  ],
}

/** The soup with its first step linking the olive oil and its second linking the chilli and the flour. */
export const linkedSoup: RecipeDetail = {
  ...soup,
  stepGroups: [
    {
      id: 's1',
      name: 'Cook',
      steps: [
        { id: 'a', text: 'Warm the oil.', links: [{ lineId: 'oil', start: 9, length: 3 }] },
        {
          id: 'b',
          text: 'Add chilli and flour.',
          links: [
            { lineId: 'chilli', start: 4, length: 6 },
            { lineId: 'flour', start: 15, length: 5 },
          ],
        },
      ],
    },
    { id: 's2', name: null, steps: [{ id: 'c', text: 'Serve hot.', links: [] }] },
  ],
}

export const pizzaId = '33333333-0000-4000-8000-000000000001'
export const doughId = '33333333-0000-4000-8000-000000000002'

/** Pizza Margherita, whose line "1 batch pizza dough" uses the recipe Pizza dough. */
export const pizzaWithDough: RecipeDetail = {
  id: pizzaId,
  title: 'Pizza Margherita',
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: '2026-12-01T10:00:00Z',
  version: 2,
  ingredientGroups: [
    {
      id: 'pg1',
      name: null,
      lines: [
        line('dough', { text: '1 batch pizza dough', food: 'pizza dough', subRecipe: { id: doughId, title: 'Pizza dough' } }),
        line('cheese', { text: '200 g mozzarella', quantity: frac(200), unit: 'g', food: 'mozzarella' }),
      ],
    },
  ],
  stepGroups: [{ id: 'ps1', name: null, steps: [{ id: 'pa', text: 'Bake it.', links: [] }] }],
}

export const household = {
  id: householdId,
  name: 'Home',
  role: 'Owner',
  members: [{ accountId: '7d6b0b1e-0000-4000-8000-000000000001', displayName: 'Cook', role: 'Owner' }],
}
