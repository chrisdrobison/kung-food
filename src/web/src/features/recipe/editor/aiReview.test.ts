import { describe, expect, it } from 'vitest'
import type { ImportDraftDetail } from '@/api'
import { aiNotice, aiReviewOf } from './aiReview'

const draft = (over: Partial<ImportDraftDetail> = {}) =>
  ({
    ingredientGroups: [
      { name: null, lines: [{ suggestedByAi: false }, { suggestedByAi: true }] },
      { name: 'Sauce', lines: [{ suggestedByAi: true }] },
    ],
    aiFilled: { title: false, ingredients: false, steps: false },
    needsAiReview: true,
    ...over,
  }) as unknown as ImportDraftDetail

describe('what AI filled in on a draft', () => {
  it('is nothing to review when the server says no part came from a model', () => {
    expect(aiReviewOf(draft({ needsAiReview: false }))).toBeUndefined()
  })

  it('counts the lines AI read across every group and carries the part marks', () => {
    expect(aiReviewOf(draft({ aiFilled: { title: true, ingredients: false, steps: true } }))).toEqual({
      title: true,
      ingredients: false,
      steps: true,
      suggestedLines: 2,
    })
  })
})

describe('the notice at the top of the review', () => {
  it('names the parts copied from the page text and the lines AI read, in plain sentences', () => {
    expect(aiNotice({ title: true, ingredients: true, steps: true, suggestedLines: 3 })).toBe(
      "AI copied the title, the ingredients and the steps from the page's text because the page's recipe data lacked them. It also read 3 ingredient lines the app could not. AI can be wrong, so check what is marked against the page before you save.",
    )
  })

  it('says only the lines when no part came from the page text', () => {
    expect(aiNotice({ title: false, ingredients: false, steps: false, suggestedLines: 1 })).toBe(
      'AI read 1 ingredient line the app could not. AI can be wrong, so check what is marked against the page before you save.',
    )
  })

  it('says only the part when no line was read', () => {
    expect(aiNotice({ title: false, ingredients: false, steps: true, suggestedLines: 0 })).toContain('AI copied the steps from')
  })
})
