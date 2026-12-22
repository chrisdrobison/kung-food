import { describe, expect, it } from 'vitest'
import { summariseFoods } from './foodsSummary'

describe('the foods a person does not eat, in one line', () => {
  it('lists allergies first, then foods they do not eat, in lower case', () => {
    expect(
      summariseFoods([
        { food: 'm', name: 'Mushroom', kind: 'Avoids' },
        { food: 'p', name: 'Peanut', kind: 'Allergy' },
        { food: 'c', name: 'Cashew', kind: 'Allergy' },
      ]),
    ).toBe('Allergy: peanut, cashew · Does not eat: mushroom')
  })

  it('names only the kind there is, and nothing for no foods', () => {
    expect(summariseFoods([{ food: 'm', name: 'Mushroom', kind: 'Avoids' }])).toBe('Does not eat: mushroom')
    expect(summariseFoods([])).toBe('')
  })
})
