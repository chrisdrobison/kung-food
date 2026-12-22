import { describe, expect, it } from 'vitest'
import type { ImportDraftDetail } from '@/api'
import { formatAiMark, getAiReview } from './aiReview'

const makeDraft = (over: Partial<ImportDraftDetail> = {}) =>
  ({
    aiFilled: { title: false, ingredients: false, steps: false },
    needsAiReview: true,
    ...over,
  }) as unknown as ImportDraftDetail

describe('what AI filled in on a draft', () => {
  it('is nothing to review when the server says no part came from a model', () => {
    expect(getAiReview(makeDraft({ needsAiReview: false }))).toBeUndefined()
  })

  it('carries the part marks', () => {
    expect(getAiReview(makeDraft({ aiFilled: { title: true, ingredients: false, steps: true } }))).toEqual({
      title: true,
      ingredients: false,
      steps: true,
      scan: false,
    })
  })

  it('says it was read from a scan or photo when the method is ImageRead', () => {
    expect(getAiReview(makeDraft({ method: 'ImageRead', aiFilled: { title: true, ingredients: true, steps: true } }))!.scan).toBe(true)
  })
})

describe('a draft read from a scan or photo', () => {
  const scan = { title: true, ingredients: true, steps: true, scan: true }

  it('words the marks for the scan, and for a page otherwise', () => {
    expect(formatAiMark(scan)).toBe('Read by AI')
    expect(formatAiMark({ ...scan, scan: false })).toBe('Filled in by AI')
  })
})
