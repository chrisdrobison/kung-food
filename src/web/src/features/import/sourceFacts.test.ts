import { describe, expect, it } from 'vitest'
import type { ImportDraftDetail } from '@/api'
import { gapsOf, methodSentence } from './sourceFacts'

const bare = { completeness: { hasName: false, hasIngredients: false, hasSteps: false, hasImage: false } } as ImportDraftDetail

describe('what an import says about its source', () => {
  it('says "in the text" for pasted text and "on the page" for a page', () => {
    expect(gapsOf(bare, true)).toEqual([
      'No title was found in the text.',
      'Fewer than two ingredients were found in the text.',
      'No steps were found in the text.',
    ])
    expect(gapsOf(bare)[0]).toBe('No title was found on the page.')
  })

  it('says pasted text was read from its headings', () => {
    expect(methodSentence('PastedText')).toBe('Read from the headings in the text you pasted.')
    expect(methodSentence('PastedText', true)).toBe('No Ingredients or Method heading was found in the text you pasted.')
  })

  it('says file text was read from its headings, and says where the headings were missing', () => {
    expect(methodSentence('DocumentText')).toBe('Read from the headings in the text taken from the file.')
    expect(methodSentence('ImageRead')).toBe('Read from a scan or photo by AI. There is no text to compare it with, so check it against your file.')
    expect(methodSentence('DocumentText', true)).toBe('No Ingredients or Method heading was found in the text taken from the file.')
  })
})
