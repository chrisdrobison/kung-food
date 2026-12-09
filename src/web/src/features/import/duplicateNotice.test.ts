import { describe, expect, it } from 'vitest'
import type { ImportDuplicateDetail } from '@/api'
import { duplicateChoices, duplicateNoticeOf } from './duplicateNotice'

const same: ImportDuplicateDetail = { recipeId: 'a', title: 'Our pancakes', reason: 'SameSource' }
const similar: ImportDuplicateDetail = { recipeId: 'b', title: 'Fluffy pancakes', reason: 'SimilarContent' }

describe('telling the member about a recipe they already have', () => {
  it('says nothing when there are no duplicates', () => {
    expect(duplicateNoticeOf([])).toBeNull()
    expect(duplicateNoticeOf(undefined)).toBeNull()
  })

  it('says the recipe is from the same page when any duplicate came from it, even if a similar one is listed first', () => {
    expect(duplicateNoticeOf([similar, same])!.title).toBe('You already have this recipe from the same page')
  })

  it('says it only looks like a recipe they have when none came from the same page', () => {
    expect(duplicateNoticeOf([similar])!.title).toBe('This looks like a recipe you already have')
  })

  it('lists each recipe in the order given, with a link to open it and the reason in words', () => {
    const notice = duplicateNoticeOf([same, similar])!

    expect(notice.items).toEqual([
      { recipeId: 'a', title: 'Our pancakes', why: 'saved from the same page', to: '/recipes/a' },
      { recipeId: 'b', title: 'Fluffy pancakes', why: 'a similar title and the same kind of ingredients', to: '/recipes/b' },
    ])
    expect(notice.choices).toBe(duplicateChoices)
  })
})
