import type { ImportDraftDetail } from '@/api'

export function getHost(url: string) {
  try {
    return new URL(url).host.replace(/^www\./, '')
  } catch {
    return url
  }
}

/** A web address that is safe to put in a link: only http and https. */
export const isLinkable = (url: string | null | undefined): url is string => !!url && /^https?:\/\//i.test(url)

/** How an AI-read draft was made, for one with no notice that AI can be wrong; other methods say nothing. */
export const formatAiMethodSentence = (draft: ImportDraftDetail) =>
  draft.needsAiReview
    ? null
    : draft.method === 'ImageRead'
      ? 'Read by AI from a scan or photo, so check it against your file.'
      : draft.method === 'PageText'
        ? "The page has no recipe data, so AI copied the recipe from the page's text."
        : null

/** What the draft lacks, in the words of the source: a page, or the text a member pasted or a file gave. */
export function findDraftGaps(draft: ImportDraftDetail, pasted = false) {
  const where = draft.method === 'ImageRead' ? 'in the file' : pasted ? 'in the text' : 'on the page'
  const gaps: string[] = []
  if (!draft.completeness.hasName) gaps.push(`No title was found ${where}.`)
  if (!draft.completeness.hasIngredients) gaps.push(`Fewer than two ingredients were found ${where}.`)
  if (!draft.completeness.hasSteps) gaps.push(`No steps were found ${where}.`)
  return gaps
}

export function formatDuration(seconds: number | string | null) {
  if (seconds === null) return null
  const minutes = Math.round(Number(seconds) / 60)
  if (!Number.isFinite(minutes) || minutes <= 0) return null
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  return [hours > 0 ? `${hours} h` : '', rest > 0 ? `${rest} min` : ''].filter(Boolean).join(' ')
}

/** What the page says about yield and times, as it said them. The review editor starts from them. */
export function listPageFacts(draft: ImportDraftDetail) {
  const facts: { label: string; value: string }[] = []
  if (draft.yield) facts.push({ label: 'Yield', value: draft.yield })
  for (const [label, seconds] of [
    ['Prep time', draft.prepTimeSeconds],
    ['Cook time', draft.cookTimeSeconds],
    ['Total time', draft.totalTimeSeconds],
  ] as const) {
    const text = formatDuration(seconds)
    if (text) facts.push({ label, value: text })
  }
  return facts
}
