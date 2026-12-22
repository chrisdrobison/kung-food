import { describe, expect, it } from 'vitest'
import type { FoodExclusionKind, RecipeFoodConflictDetail } from '@/api'
import { buildFoodConflictNotices } from './foodConflictNotices'

const conflict = (eaterName: string, food: string, kind: FoodExclusionKind): RecipeFoodConflictDetail => ({
  eaterId: `id-${eaterName}`,
  eaterName,
  food: food.toLowerCase().replace(/ /g, '-'),
  foodName: food,
  kind,
  lineIds: ['line'],
})

describe('the notices for the foods on a recipe that someone does not eat', () => {
  it('says an allergy and an avoided food in their own words', () => {
    expect(buildFoodConflictNotices([conflict('Sam', 'Peanut', 'Allergy'), conflict('Robin', 'Mushroom', 'Avoids')]).map((n) => n.text)).toEqual([
      'Contains peanut: Sam is allergic.',
      'Contains mushroom: Robin does not eat it.',
    ])
  })

  it('puts allergies first, then foods by name, whatever order they came in', () => {
    const notices = buildFoodConflictNotices([
      conflict('Robin', 'Mushroom', 'Avoids'),
      conflict('Sam', 'Soy', 'Allergy'),
      conflict('Ada', 'Olive', 'Avoids'),
      conflict('Sam', 'Egg', 'Allergy'),
    ])

    expect(notices.map((n) => [n.kind, n.food])).toEqual([
      ['Allergy', 'egg'],
      ['Allergy', 'soy'],
      ['Avoids', 'mushroom'],
      ['Avoids', 'olive'],
    ])
  })

  it('groups the eaters of one food and kind in name order', () => {
    const notices = buildFoodConflictNotices([
      conflict('Sam', 'Peanut', 'Allergy'),
      conflict('robin', 'Peanut', 'Allergy'),
      conflict('Ada', 'Peanut', 'Allergy'),
      conflict('Sam', 'Mushroom', 'Avoids'),
      conflict('Robin', 'Mushroom', 'Avoids'),
    ])

    expect(notices.map((n) => n.text)).toEqual([
      'Contains peanut: Ada, robin and Sam are allergic.',
      'Contains mushroom: Robin and Sam do not eat it.',
    ])
  })

  it('keeps an allergy and an avoided food apart when they are the same food', () => {
    const notices = buildFoodConflictNotices([conflict('Sam', 'Peanut', 'Allergy'), conflict('Robin', 'Peanut', 'Avoids')])

    expect(notices.map((n) => n.text)).toEqual(['Contains peanut: Sam is allergic.', 'Contains peanut: Robin does not eat it.'])
  })

  it('has nothing to say with no conflicts', () => {
    expect(buildFoodConflictNotices([])).toEqual([])
  })
})
