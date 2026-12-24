import type { ImportDraftDetail, NewRecipe, RecipeDetail, YieldDetail } from '@/api'
import { formatMinutes } from '../servings'
import { formatMakes, readMakes, readTime } from './factText'
import { TAGS_MAX, TAG_MAX_LENGTH, buildTagKey } from '../tags'

export const NOTES_MAX = 20
export const NOTE_MAX_LENGTH = 2000

export interface NoteDraft {
  key: string
  text: string
}

/** The yield, times, notes and tags of a recipe as the editor holds them: text a person typed. */
export interface FactsDraft {
  makes: string
  /** The stored yield and the words it was shown as; sent back as it was while the words stay. */
  storedMakes?: { text: string; value: YieldDetail }
  prepMinutes: string
  cookMinutes: string
  totalMinutes: string
  notes: NoteDraft[]
  tags: string[]
}

export interface FactsProblem {
  field: string
  message: string
}

let counter = 0
export const createNoteKey = () => `n${++counter}`

export const createBlankFacts = (): FactsDraft => ({
  makes: '',
  prepMinutes: '',
  cookMinutes: '',
  totalMinutes: '',
  notes: [],
  tags: [],
})

const formatMinutesText = (value: number | string | null | undefined) => (value === null || value === undefined ? '' : formatMinutes(Number(value)))

type StoredFacts = Pick<RecipeDetail, 'yield' | 'prepMinutes' | 'cookMinutes' | 'totalMinutes' | 'notes' | 'tags'>

/** The editor facts of a stored recipe; missing members read as empty. */
export function toFactsFromRecipe(stored: Partial<StoredFacts>): FactsDraft {
  const makes = formatMakes(stored.yield)
  return {
    makes,
    ...(stored.yield ? { storedMakes: { text: makes, value: stored.yield } } : {}),
    prepMinutes: formatMinutesText(stored.prepMinutes),
    cookMinutes: formatMinutesText(stored.cookMinutes),
    totalMinutes: formatMinutesText(stored.totalMinutes),
    notes: (stored.notes ?? []).map((text) => ({ key: createNoteKey(), text })),
    tags: [...(stored.tags ?? [])],
  }
}

type ImportedFacts = Pick<ImportDraftDetail, 'parsedYield' | 'prepMinutes' | 'cookMinutes' | 'totalMinutes' | 'notes' | 'suggestedTags'>

/** What the review editor starts from: the page's yield as code read it, its times in whole minutes, its notes and the tags its keywords offer. */
export const toFactsFromImport = (draft: Partial<ImportedFacts>): FactsDraft =>
  toFactsFromRecipe({
    yield: draft.parsedYield,
    prepMinutes: draft.prepMinutes,
    cookMinutes: draft.cookMinutes,
    totalMinutes: draft.totalMinutes,
    notes: draft.notes,
    tags: draft.suggestedTags,
  })

const isBlank = (text: string) => text.trim() === ''

export const listFilledNotes = (notes: NoteDraft[]) => notes.filter((note) => !isBlank(note.text))

const timeFields = [
  ['prepMinutes', 'prep'],
  ['cookMinutes', 'cook'],
  ['totalMinutes', 'total'],
] as const

const isUntouched = (facts: FactsDraft) => facts.storedMakes !== undefined && facts.makes === facts.storedMakes.text

/** What stops a save, one problem per field, in the order the form shows them. */
export function checkFacts(facts: FactsDraft): FactsProblem[] {
  const problems: FactsProblem[] = []
  const makes = readMakes(facts.makes)
  if (!makes.ok && !isUntouched(facts)) problems.push({ field: 'yield', message: makes.message })

  for (const [field, label] of timeFields)
    if (!readTime(facts[field]).ok)
      problems.push({ field, message: `Enter the ${label} time such as 45 min or 1 hr 15 min, or leave it empty.` })

  const notes = listFilledNotes(facts.notes)
  if (notes.length > NOTES_MAX) problems.push({ field: 'notes', message: `Keep to ${NOTES_MAX} notes or fewer.` })
  facts.notes.forEach((note, at) => {
    if (note.text.trim().length > NOTE_MAX_LENGTH)
      problems.push({ field: `notes[${at}]`, message: `Keep each note to ${NOTE_MAX_LENGTH} characters or fewer.` })
  })
  if (facts.tags.length > TAGS_MAX) problems.push({ field: 'tags', message: `Keep to ${TAGS_MAX} tags or fewer.` })
  facts.tags.forEach((tag, at) => {
    if (tag.length > TAG_MAX_LENGTH) problems.push({ field: `tags[${at}]`, message: `Keep each tag to ${TAG_MAX_LENGTH} characters or fewer.` })
    else if (facts.tags.findIndex((other) => buildTagKey(other) === buildTagKey(tag)) !== at)
      problems.push({ field: `tags[${at}]`, message: 'Each tag can be added once, whatever its capitals or accents.' })
  })
  return problems
}

type FactsBody = Pick<NewRecipe, 'yield' | 'prepMinutes' | 'cookMinutes' | 'totalMinutes' | 'notes' | 'tags'>

/** The members to send for checked facts; the ones that are empty are left out, which removes them. */
export function buildFactsBody(facts: FactsDraft): FactsBody {
  const body: FactsBody = {}
  const makes = readMakes(facts.makes)
  const sent = isUntouched(facts) ? facts.storedMakes!.value : makes.ok ? makes.value : null
  if (sent) body.yield = sent
  for (const [field] of timeFields) {
    const time = readTime(facts[field])
    if (time.ok && time.minutes !== null) body[field] = time.minutes
  }
  const notes = listFilledNotes(facts.notes).map((note) => note.text.trim())
  if (notes.length > 0) body.notes = notes
  if (facts.tags.length > 0) body.tags = [...facts.tags]
  return body
}
