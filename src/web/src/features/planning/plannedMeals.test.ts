import { describe, expect, it } from 'vitest'
import type { PlannedMealDetail } from '@/api'
import { isAwaitingOutcome, formatWaitingWords } from './plannedMeals'

const makeMeal = (over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id: 'm',
  day: '2026-12-15',
  position: 0,
  kind: 'Recipe',
  recipeGone: false,
  shopped: false,
  scale: { numerator: 1, denominator: 1 },
  eaterIds: [],
  everyone: true,
  foodConflicts: [],
  outcome: { kind: 'None' },
  ...over,
})

describe('whether a meal asks how it went', () => {
  const today = '2026-12-16'

  it('asks from the meal day on, never before', () => {
    expect(isAwaitingOutcome(makeMeal({ day: '2026-12-15' }), today)).toBe(true)
    expect(isAwaitingOutcome(makeMeal({ day: today }), today)).toBe(true)
    expect(isAwaitingOutcome(makeMeal({ day: '2026-12-17' }), today)).toBe(false)
  })

  it('asks only for a recipe meal whose recipe is there and that nobody answered', () => {
    expect(isAwaitingOutcome(makeMeal({ kind: 'EatingOut' }), today)).toBe(false)
    expect(isAwaitingOutcome(makeMeal({ kind: 'Leftovers' }), today)).toBe(false)
    expect(isAwaitingOutcome(makeMeal({ recipeGone: true }), today)).toBe(false)
    expect(isAwaitingOutcome(makeMeal({ outcome: { kind: 'Skipped' } }), today)).toBe(false)
    expect(isAwaitingOutcome(makeMeal({ outcome: { kind: 'Cooked' } }), today)).toBe(false)
  })
})

describe('the banner words', () => {
  it('name last week and count in the singular and plural', () => {
    expect(formatWaitingWords(1)).toBe('1 meal from last week has no answer.')
    expect(formatWaitingWords(2)).toBe('2 meals from last week have no answer.')
  })
})
