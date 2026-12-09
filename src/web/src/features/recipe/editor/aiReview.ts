import type { ImportDraftDetail } from '@/api'

/** What a model filled in on an import's draft, and so what the member must confirm before saving. */
export interface AiReview {
  title: boolean
  ingredients: boolean
  steps: boolean
  suggestedLines: number
  /** True when the draft was read by a model from a scan or photo, so there is no text to check it against. */
  scan: boolean
}

export function aiReviewOf(draft: ImportDraftDetail): AiReview | undefined {
  if (!draft.needsAiReview) return undefined
  return {
    title: draft.aiFilled.title,
    ingredients: draft.aiFilled.ingredients,
    steps: draft.aiFilled.steps,
    scan: draft.method === 'ImageRead',
    suggestedLines: draft.ingredientGroups.reduce((total, group) => total + group.lines.filter((line) => line.suggestedByAi).length, 0),
  }
}

const list = (parts: string[]) => (parts.length < 2 ? (parts[0] ?? '') : `${parts.slice(0, -1).join(', ')} and ${parts[parts.length - 1]}`)

/** One or two plain sentences: what AI filled in, and that it may be wrong. */
export function aiNotice(review: AiReview): string {
  const parts = [review.title && 'the title', review.ingredients && 'the ingredients', review.steps && 'the steps'].filter(
    (part): part is string => !!part,
  )
  const lines = review.suggestedLines
  if (review.scan) {
    return `AI read ${list(parts)} from the scan or photo. AI can be wrong and there is no text to compare it with, so check what is marked against your file before you save.`
  }
  const filled = parts.length > 0 ? `AI copied ${list(parts)} from the page's text because the page's recipe data lacked ${parts.length === 1 ? 'it' : 'them'}.` : ''
  const read =
    lines > 0 ? `${filled ? 'It also' : 'AI'} read ${lines === 1 ? '1 ingredient line' : `${lines} ingredient lines`} the app could not.` : ''
  return `${[filled, read].filter(Boolean).join(' ')} AI can be wrong, so check what is marked against the page before you save.`
}

/** The words of the mark beside a part AI filled in. */
export function aiMarkText(review: AiReview | undefined, part: 'title' | 'ingredients' | 'steps'): string {
  const check = part === 'title' ? 'Check it.' : part === 'ingredients' ? 'Check every line.' : 'Check every step.'
  return review?.scan ? `Read by AI from the scan or photo. ${check}` : `Filled in by AI from the page's text. ${check}`
}

export const aiConfirmLabel = 'I have checked the parts AI filled in'
export const aiConfirmMissing = 'Check the parts AI filled in, then tick the box to save.'
