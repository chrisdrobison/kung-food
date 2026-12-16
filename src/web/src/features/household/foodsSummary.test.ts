import { describe, expect, it } from 'vitest'
import { foodsSummary } from './foodsSummary'

describe('the foods a person does not eat, in one line', () => {
  it('lists allergies first, then foods they do not eat, in lower case', () => {
    expect(
      foodsSummary([
        { food: 'm', name: 'Mushroom', kind: 'Avoids' },
        { food: 'p', name: 'Peanut', kind: 'Allergy' },
        { food: 'c', name: 'Cashew', kind: 'Allergy' },
      ]),
    ).toBe('Allergy: peanut, cashew · Does not eat: mushroom')
  })

  it('names only the kind there is, and nothing for no foods', () => {
    expect(foodsSummary([{ food: 'm', name: 'Mushroom', kind: 'Avoids' }])).toBe('Does not eat: mushroom')
    expect(foodsSummary([])).toBe('')
  })
})
