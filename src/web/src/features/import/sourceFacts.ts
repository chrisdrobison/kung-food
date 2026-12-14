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

export const methodSentence = (method: ImportDraftMethod, unsplit = false) =>
  unsplit
    ? `No Ingredients or Method heading was found in the text ${method === 'DocumentText' ? 'taken from the file' : 'you pasted'}.`
    : method === 'JsonLd'
    ? "Read from the page's JSON-LD recipe data."
    : method === 'Microdata'
      ? "Read from the page's microdata recipe markup."
      : method === 'PaprikaFile'
        ? 'Read from the fields of the Paprika file, with no AI.'
        : method === 'PastedText'
        ? 'Read from the headings in the text you pasted.'
        : method === 'DocumentText'
          ? 'Read from the headings in the text taken from the file.'
          : method === 'ImageRead'
            ? 'Read by AI from a scan or photo, so check it against your file.'
            : "The page has no recipe data, so AI copied the recipe from the page's text."

/** What the draft lacks, in the words of the source: a page, or the text a member pasted or a file gave. */
export function gapsOf(draft: ImportDraftDetail, pasted = false) {
  const where = draft.method === 'ImageRead' ? 'in the file' : pasted ? 'in the text' : 'on the page'
  const gaps: string[] = []
  if (!draft.completeness.hasName) gaps.push(`No title was found ${where}.`)
  if (!draft.completeness.hasIngredients) gaps.push(`Fewer than two ingredients were found ${where}.`)
  if (!draft.completeness.hasSteps) gaps.push(`No steps were found ${where}.`)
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

/** What the page says about yield and times, as it said them. The review editor starts from them. */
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
