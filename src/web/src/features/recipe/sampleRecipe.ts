import { Units, exact, range, ratio, toTaste } from '@/kitchen'
import type { Recipe } from './recipeView'

const clove = { singular: 'clove', plural: 'cloves' }

export const sampleRecipe: Recipe = {
  id: 'sample-lentil-soup',
  title: 'Sample lentil and potato soup',
  summary: 'A hard-coded recipe that checks scaling, units and offline use. It is not saved anywhere.',
  groups: [
    {
      title: 'Soup',
      ingredients: [
        { name: 'red lentils', quantity: exact(ratio(1n), Units.Cup) },
        { name: 'vegetable stock', quantity: exact(ratio(2n), Units.Cup) },
        { name: 'coconut milk', quantity: exact(ratio(3n, 4n), Units.Cup) },
        { name: 'potatoes, peeled and diced', quantity: exact(ratio(1n), Units.Pound) },
        { name: 'garlic', quantity: exact(ratio(4n)), names: clove },
      ],
    },
    {
      title: 'Spices and finish',
      ingredients: [
        { name: 'olive oil', quantity: exact(ratio(1n), Units.Tablespoon) },
        { name: 'ground cumin', quantity: exact(ratio(1n, 2n), Units.Teaspoon) },
        { name: 'chilli flakes', quantity: range(ratio(1n, 2n), ratio(1n), Units.Teaspoon) },
        { name: 'salt', quantity: toTaste() },
      ],
    },
  ],
  method: [
    'Warm the oil in a large pot and cook the garlic and cumin for a minute.',
    'Add the lentils, potatoes and stock. Bring to a boil, then simmer until the lentils fall apart.',
    'Stir in the coconut milk and chilli flakes and heat through.',
    'Season with salt and serve hot.',
  ],
  notes: [
    'Change the scale or the units and every amount is worked out again from the stored recipe.',
    'Your choice is remembered on this device for this recipe.',
  ],
}
