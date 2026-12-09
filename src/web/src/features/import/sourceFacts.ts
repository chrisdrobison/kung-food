import type { ImportDraftDetail, ImportDraftMethod } from '@/api'

export function hostOf(url: string) {
  try {
    return new URL(url).host.replace(/^www\./, '')
  } catch {
    return url
  }
}

/** A web address that is safe to put in a link: only http and https. */
export const linkable = (url: string | null | undefined): url is string => !!url && /^https?:\/\//i.test(url)

export const methodSentence = (method: ImportDraftMethod) =>
  method === 'JsonLd'
    ? "Read from the page's JSON-LD recipe data."
    : method === 'Microdata'
      ? "Read from the page's microdata recipe markup."
      : "The page has no recipe data, so AI copied the recipe from the page's text."

export function gapsOf(draft: ImportDraftDetail) {
  const gaps: string[] = []
  if (!draft.completeness.hasName) gaps.push('No title was found on the page.')
  if (!draft.completeness.hasIngredients) gaps.push('Fewer than two ingredients were found on the page.')
  if (!draft.completeness.hasSteps) gaps.push('No steps were found on the page.')
  return gaps
}

export function durationText(seconds: number | string | null) {
  if (seconds === null) return null
  const minutes = Math.round(Number(seconds) / 60)
  if (!Number.isFinite(minutes) || minutes <= 0) return null
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  return [hours > 0 ? `${hours} h` : '', rest > 0 ? `${rest} min` : ''].filter(Boolean).join(' ')
}

/** What the page says about yield and times, which the recipe has no place for yet. */
export function pageFacts(draft: ImportDraftDetail) {
  const facts: { label: string; value: string }[] = []
  if (draft.yield) facts.push({ label: 'Yield', value: draft.yield })
  for (const [label, seconds] of [
    ['Prep time', draft.prepTimeSeconds],
    ['Cook time', draft.cookTimeSeconds],
    ['Total time', draft.totalTimeSeconds],
  ] as const) {
    const text = durationText(seconds)
    if (text) facts.push({ label, value: text })
  }
  return facts
}
