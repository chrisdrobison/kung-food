import { describe, expect, it } from 'vitest'
import { formatListStatus } from './listStatus'

describe('what the recipe list says it shows', () => {
  it('counts a search', () => {
    expect(formatListStatus({ term: 'lime', shown: 4, total: 12, filtered: false })).toBe('4 recipes match "lime".')
    expect(formatListStatus({ term: 'lime', shown: 1, total: 12, filtered: true })).toBe('1 recipe matches "lime".')
    expect(formatListStatus({ term: 'lime', shown: 0, total: 12, filtered: false })).toBe('No recipes match "lime".')
    expect(formatListStatus({ term: 'lime', shown: 0, total: 12, filtered: true })).toBe('No recipes match "lime" with these filters.')
  })

  it('counts what the filters show of all the recipes, and says nothing without any', () => {
    expect(formatListStatus({ term: '', shown: 4, total: 12, filtered: true })).toBe('4 of 12 recipes.')
    expect(formatListStatus({ term: '', shown: 1, total: 1, filtered: true })).toBe('1 of 1 recipe.')
    expect(formatListStatus({ term: '', shown: 0, total: 12, filtered: true })).toBe('No recipes match these filters.')
    expect(formatListStatus({ term: '', shown: 12, total: 12, filtered: false })).toBe('')
  })
})
