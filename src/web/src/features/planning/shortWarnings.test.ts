import { describe, expect, it } from 'vitest'
import { listShortWarnings } from './shortWarnings'

describe('short food warnings', () => {
  it('are one line for each eater, allergies first', () => {
    const conflict = (eaterName: string, foodName: string, kind: 'Allergy' | 'Avoids') => ({ eaterId: eaterName, eaterName, food: foodName, foodName, kind, lineIds: [] })
    expect(listShortWarnings([conflict('Robin', 'Olives', 'Avoids'), conflict('Casey', 'Sesame', 'Allergy'), conflict('Casey', 'Peanut', 'Allergy')])).toEqual([
      { key: 'Allergy:Casey', allergy: true, text: 'Casey: peanut, sesame' },
      { key: 'Avoids:Robin', allergy: false, text: 'Robin: olives' },
    ])
  })
})
