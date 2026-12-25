import { describe, expect, it } from 'vitest'
import type { EaterFoodDetail } from '@/api'
import { describeFoods } from './foodsSummary'

const keep = (kind: EaterFoodDetail['kind'], ...names: string[]): EaterFoodDetail[] => names.map((name) => ({ food: name.toLowerCase(), name, kind }))

describe('the foods a person does not eat, as the page says them', () => {
  it.each([
    [['Sesame'], 'Allergic to sesame'],
    [['Peanut', 'Cashew'], 'Allergic to peanut and cashew'],
    [['Peanut', 'Cashew', 'Sesame'], 'Allergic to peanut, cashew and sesame'],
  ])('names every allergy: %j', (names, words) => {
    expect(describeFoods(keep('Allergy', ...names))).toEqual({ allergies: words, avoids: null })
  })

  it('keeps what they do not eat apart from the allergies', () => {
    expect(describeFoods([...keep('Avoids', 'Cilantro'), ...keep('Allergy', 'Sesame')])).toEqual({
      allergies: 'Allergic to sesame',
      avoids: 'Does not eat cilantro',
    })
  })

  it('says nothing of either for someone with no foods', () => {
    expect(describeFoods([])).toEqual({ allergies: null, avoids: null })
  })
})
