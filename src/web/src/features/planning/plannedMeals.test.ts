import { describe, expect, it } from 'vitest'
import type { PlannedMealDetail } from '@/api'
import { asks, waitingWords } from './plannedMeals'

const meal = (over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id: 'm',
  day: '2026-12-15',
  position: 0,
  kind: 'Recipe',
  recipeGone: false,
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
    expect(asks(meal({ day: '2026-12-15' }), today)).toBe(true)
    expect(asks(meal({ day: today }), today)).toBe(true)
    expect(asks(meal({ day: '2026-12-17' }), today)).toBe(false)
  })

  it('asks only for a recipe meal whose recipe is there and that nobody answered', () => {
    expect(asks(meal({ kind: 'EatingOut' }), today)).toBe(false)
    expect(asks(meal({ kind: 'Leftovers' }), today)).toBe(false)
    expect(asks(meal({ recipeGone: true }), today)).toBe(false)
    expect(asks(meal({ outcome: { kind: 'Skipped' } }), today)).toBe(false)
    expect(asks(meal({ outcome: { kind: 'Cooked' } }), today)).toBe(false)
  })
})

describe('the banner words', () => {
  it('say what is true of the counts', () => {
    expect(waitingWords(1, 0)).toBe('1 meal is waiting for an answer.')
    expect(waitingWords(2, 0)).toBe('2 meals are waiting for an answer.')
    expect(waitingWords(0, 1)).toBe('1 meal is waiting for an answer from last week.')
    expect(waitingWords(1, 1)).toBe('2 meals are waiting for an answer: 1 this week, 1 last week.')
  })
})
