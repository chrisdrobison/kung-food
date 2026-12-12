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

/** One plain sentence: that AI may be wrong, and what to check. */
export function aiNotice(review: AiReview): string {
  const parts = [review.title && 'the title', review.ingredients && 'the ingredients', review.steps && 'the steps'].filter(
    (part): part is string => !!part,
  )
  const lines = review.suggestedLines
  if (review.scan) return `AI can be wrong: check ${list(parts)} against your file.`
  if (lines > 0) parts.push(lines === 1 ? '1 marked ingredient line' : `${lines} marked ingredient lines`)
  return `AI can be wrong: check ${list(parts)} against the page.`
}

/** The words of the mark beside a part AI filled in. */
export function aiMarkText(review: AiReview | undefined, part: 'title' | 'ingredients' | 'steps'): string {
  const check = part === 'title' ? 'Check it.' : part === 'ingredients' ? 'Check every line.' : 'Check every step.'
  return review?.scan ? `Read by AI from the scan or photo. ${check}` : `Filled in by AI from the page's text. ${check}`
}

export const aiConfirmLabel = 'I have checked the parts AI filled in'
export const aiConfirmMissing = 'Check the parts AI filled in, then tick the box to save.'
