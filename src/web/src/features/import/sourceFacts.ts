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

/** What a draft was read from: a web page, pasted text, a file's text, a photo or several that can be shown, or a scan that cannot. */
export type SourceKind = 'page' | 'text' | 'fileText' | 'photo' | 'photos' | 'scan'

/** The source's name, the button that shows it, where something was not found in it and what to check the draft against. */
export const sourceWords: Record<SourceKind, { name: string; show: string; where: string; against: string }> = {
  page: { name: 'The page', show: 'Show the page', where: 'on the page', against: 'the page' },
  text: { name: 'The pasted text', show: 'Show the text', where: 'in the text', against: 'the text' },
  fileText: { name: "The file's text", show: 'Show the text', where: 'in the file', against: "the file's text" },
  photo: { name: 'Your photo', show: 'Show the photo', where: 'in the photo', against: 'your photo' },
  photos: { name: 'Your photos', show: 'Show the photos', where: 'in the photos', against: 'your photos' },
  scan: { name: 'The file', show: 'Show the file', where: 'in the file', against: 'your file' },
}

export function getSourceKind(draft: ImportDraftDetail, pasted: boolean, file: boolean, pictures = 0): SourceKind {
  if (draft.method === 'ImageRead') return pictures === 0 ? 'scan' : pictures === 1 ? 'photo' : 'photos'
  return file ? 'fileText' : pasted ? 'text' : 'page'
}

/** Only a page's recipe data is read for a yield and times reliably enough to say they are not there. */
const readsFacts = (method: ImportDraftDetail['method']) => method === 'JsonLd' || method === 'Microdata'

/** Only recipe data shows what a page did not say; a reading by headings or AI only shows what was not found. */
export function formatUnsaidHeading(method: ImportDraftDetail['method'], kind: SourceKind) {
  return readsFacts(method) ? "The page didn't say" : `Not found ${sourceWords[kind].where}`
}

/** Names what the source did not say, of what a recipe can hold; never the total time. */
export function listUnsaid(draft: ImportDraftDetail) {
  const { hasName, hasIngredients, hasSteps } = draft.completeness
  const hasOne = draft.ingredientGroups.some((group) => group.lines.length > 0)
  const unsaid: string[] = []
  if (!hasName) unsaid.push('Title')
  if (!hasIngredients) unsaid.push(hasOne ? 'More than one ingredient' : 'Ingredients')
  if (!hasSteps) unsaid.push('Instructions')
  if (!readsFacts(draft.method)) return unsaid
  if (!draft.yield && !draft.parsedYield) unsaid.push('How much it makes')
  if (!(Number(draft.prepTimeSeconds) > 0)) unsaid.push('Prep time')
  if (!(Number(draft.cookTimeSeconds) > 0)) unsaid.push('Cook time')
  return unsaid
}

export function formatDuration(seconds: number | string | null) {
  if (seconds === null) return null
  const minutes = Math.round(Number(seconds) / 60)
  if (!Number.isFinite(minutes) || minutes <= 0) return null
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  return [hours > 0 ? `${hours} h` : '', rest > 0 ? `${rest} min` : ''].filter(Boolean).join(' ')
}

/** Lists the yield and times a page's recipe data or a Paprika file gave that the editor could not take. */
export function listLeftovers(draft: ImportDraftDetail) {
  const leftovers: { label: string; value: string }[] = []
  if (!readsFacts(draft.method) && draft.method !== 'PaprikaFile') return leftovers
  if (draft.yield && !draft.parsedYield) leftovers.push({ label: 'Yield', value: draft.yield })
  for (const [label, seconds, minutes] of [
    ['Prep time', draft.prepTimeSeconds, draft.prepMinutes],
    ['Cook time', draft.cookTimeSeconds, draft.cookMinutes],
    ['Total time', draft.totalTimeSeconds, draft.totalMinutes],
  ] as const) {
    const text = formatDuration(seconds)
    if (text && (minutes === null || minutes === undefined)) leftovers.push({ label, value: text })
  }
  return leftovers
}
