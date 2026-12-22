import type { ImportDraftDetail } from '@/api'

/** What a model filled in on an import's draft, and so what the review screen marks. */
export interface AiReview {
  title: boolean
  ingredients: boolean
  steps: boolean
  /** True when the draft was read by a model from a scan or photo, so there is no text to check it against. */
  scan: boolean
}

export function getAiReview(draft: ImportDraftDetail): AiReview | undefined {
  if (!draft.needsAiReview) return undefined
  return {
    title: draft.aiFilled.title,
    ingredients: draft.aiFilled.ingredients,
    steps: draft.aiFilled.steps,
    scan: draft.method === 'ImageRead',
  }
}

/** The words of the mark beside a part AI filled in. */
export const formatAiMark = (review: AiReview | undefined): string => (review?.scan ? 'Read by AI' : 'Filled in by AI')
