import { describe, expect, it } from 'vitest'
import type { ImportDraftDetail } from '@/api'
import { aiMarkText, aiNotice, aiReviewOf } from './aiReview'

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
      scan: false,
    })
  })

  it('says it was read from a scan or photo when the method is ImageRead', () => {
    expect(aiReviewOf(draft({ method: 'ImageRead', aiFilled: { title: true, ingredients: true, steps: true } }))!.scan).toBe(true)
  })
})

describe('a draft read from a scan or photo', () => {
  const scan = { title: true, ingredients: true, steps: true, suggestedLines: 0, scan: true }

  it('says in one sentence that AI can be wrong and which parts to check against the file', () => {
    expect(aiNotice(scan)).toBe('AI can be wrong: check the title, the ingredients and the steps against your file.')
  })

  it('words the marks for the scan, and for a page otherwise', () => {
    expect(aiMarkText(scan, 'steps')).toBe('Read by AI from the scan or photo. Check every step.')
    expect(aiMarkText({ ...scan, scan: false }, 'title')).toBe("Filled in by AI from the page's text. Check it.")
  })
})

describe('the notice at the top of the review', () => {
  it('names the parts AI filled in and the lines it read, in one sentence', () => {
    expect(aiNotice({ title: true, ingredients: true, steps: true, suggestedLines: 3, scan: false })).toBe(
      'AI can be wrong: check the title, the ingredients, the steps and 3 marked ingredient lines against the page.',
    )
  })

  it('says only the lines when no part came from the page text', () => {
    expect(aiNotice({ title: false, ingredients: false, steps: false, suggestedLines: 1, scan: false })).toBe(
      'AI can be wrong: check 1 marked ingredient line against the page.',
    )
  })

  it('says only the part when no line was read', () => {
    expect(aiNotice({ title: false, ingredients: false, steps: true, suggestedLines: 0, scan: false })).toBe('AI can be wrong: check the steps against the page.')
  })
})
