import { describe, expect, it } from 'vitest'
import type { ImportDraftDetail } from '@/api'
import { formatAiMethodSentence, findDraftGaps } from './sourceFacts'

const bare = { completeness: { hasName: false, hasIngredients: false, hasSteps: false, hasImage: false } } as ImportDraftDetail

describe('what an import says about its source', () => {
  it('says "in the text" for pasted text and "on the page" for a page', () => {
    expect(findDraftGaps(bare, true)).toEqual([
      'No title was found in the text.',
      'Fewer than two ingredients were found in the text.',
      'No steps were found in the text.',
    ])
    expect(findDraftGaps(bare)[0]).toBe('No title was found on the page.')
  })

  it('says how an AI-read draft was made only when no notice already says AI can be wrong', () => {
    const draft = (method: ImportDraftDetail['method'], needsAiReview: boolean) => ({ method, needsAiReview }) as ImportDraftDetail

    expect(formatAiMethodSentence(draft('ImageRead', false))).toBe('Read by AI from a scan or photo, so check it against your file.')
    expect(formatAiMethodSentence(draft('PageText', false))).toBe("The page has no recipe data, so AI copied the recipe from the page's text.")
    expect(formatAiMethodSentence(draft('ImageRead', true))).toBeNull()
    expect(formatAiMethodSentence(draft('PageText', true))).toBeNull()
  })

  it('says nothing about a draft read without AI', () => {
    for (const method of ['JsonLd', 'Microdata', 'PastedText', 'DocumentText', 'PaprikaFile'] as const)
      expect(formatAiMethodSentence({ method, needsAiReview: false } as ImportDraftDetail)).toBeNull()
  })
})
