import { describe, expect, it } from 'vitest'
import type { ImportDuplicateDetail } from '@/api'
import { buildDuplicateNotice } from './duplicateNotice'

const same: ImportDuplicateDetail = { recipeId: 'a', title: 'Our pancakes', reason: 'SameSource' }
const similar: ImportDuplicateDetail = { recipeId: 'b', title: 'Fluffy pancakes', reason: 'SimilarContent' }

describe('telling the member about a recipe they already have', () => {
  it('says nothing when there are no duplicates', () => {
    expect(buildDuplicateNotice([])).toEqual([])
    expect(buildDuplicateNotice(undefined)).toEqual([])
  })

  it('puts a recipe saved from the same page first and the ones that look alike on their own line', () => {
    expect(buildDuplicateNotice([similar, same])).toEqual([
      { lead: 'You already have this page:', items: [{ recipeId: 'a', title: 'Our pancakes', to: '/recipes/a' }] },
      { lead: 'You may already have it:', items: [{ recipeId: 'b', title: 'Fluffy pancakes', to: '/recipes/b' }] },
    ])
  })

  it('has one line when none came from the same page', () => {
    expect(buildDuplicateNotice([similar]).map((line) => line.lead)).toEqual(['You may already have it:'])
  })
})
