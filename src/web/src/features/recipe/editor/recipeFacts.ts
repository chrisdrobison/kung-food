import type { ImportDraftDetail, NewRecipe, RecipeDetail, YieldDetail } from '@/api'
import { compare, createRational, sign } from '@/kitchen'
import { formatAmount, fromFraction, readAmountText, toFraction } from './quantityText'
import { TAGS_MAX, TAG_MAX_LENGTH, buildTagKey } from '../tags'

/** The most a yield amount may be, as the API holds it. */
const YIELD_AMOUNT_MAX = createRational(100000n)
export const MINUTES_MAX = 10080
export const NOTES_MAX = 20
export const NOTE_MAX_LENGTH = 2000
export const UNIT_MAX_LENGTH = 60

export interface NoteDraft {
  key: string
  text: string
}

export interface YieldDraft {
  amount: string
  amountTo: string
  unit: string
}

/** The yield, times, notes and tags of a recipe as the editor holds them: text a person typed. */
export interface FactsDraft {
  yield: YieldDraft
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
  yield: { amount: '', amountTo: '', unit: '' },
  prepMinutes: '',
  cookMinutes: '',
  totalMinutes: '',
  notes: [],
  tags: [],
})

const formatMinutesText = (value: number | string | null | undefined) => (value === null || value === undefined ? '' : String(value))

type StoredFacts = Pick<RecipeDetail, 'yield' | 'prepMinutes' | 'cookMinutes' | 'totalMinutes' | 'notes' | 'tags'>

function toYieldDraft(stored: YieldDetail | null | undefined): YieldDraft {
  if (!stored) return { amount: '', amountTo: '', unit: '' }
  try {
    return {
      amount: stored.amount ? formatAmount({ lo: fromFraction(stored.amount) }) : '',
      amountTo: stored.amountTo ? formatAmount({ lo: fromFraction(stored.amountTo) }) : '',
      unit: stored.unit ?? '',
    }
  } catch {
    return { amount: '', amountTo: '', unit: stored.unit ?? '' }
  }
}

/** The editor facts of a stored recipe; missing members read as empty. */
export const toFactsFromRecipe = (stored: Partial<StoredFacts>): FactsDraft => ({
  yield: toYieldDraft(stored.yield),
  prepMinutes: formatMinutesText(stored.prepMinutes),
  cookMinutes: formatMinutesText(stored.cookMinutes),
  totalMinutes: formatMinutesText(stored.totalMinutes),
  notes: (stored.notes ?? []).map((text) => ({ key: createNoteKey(), text })),
  tags: [...(stored.tags ?? [])],
})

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

type Reading = { ok: true; value: ReturnType<typeof createRational> | null } | { ok: false; message: string }

function readSingle(text: string, what: string): Reading {
  const reading = readAmountText(text)
  if (!reading.ok || reading.amount?.hi) return { ok: false, message: `Enter ${what} such as 6 or 1 1/2, or leave it empty.` }
  if (!reading.amount) return { ok: true, value: null }
  if (sign(reading.amount.lo) <= 0) return { ok: false, message: `Enter ${what} above 0, or leave it empty.` }
  if (compare(reading.amount.lo, YIELD_AMOUNT_MAX) > 0) return { ok: false, message: `Enter ${what} of 100000 or less.` }
  return { ok: true, value: reading.amount.lo }
}

function readMinutes(text: string): { ok: true; minutes: number | null } | { ok: false } {
  const trimmed = text.trim()
  if (trimmed === '') return { ok: true, minutes: null }
  const minutes = /^\d+$/.test(trimmed) ? Number(trimmed) : NaN
  return minutes >= 1 && minutes <= MINUTES_MAX ? { ok: true, minutes } : { ok: false }
}

const timeFields = [
  ['prepMinutes', 'prep time'],
  ['cookMinutes', 'cook time'],
  ['totalMinutes', 'total time'],
] as const

/** What stops a save, one problem per field, in the order the form shows them. */
export function checkFacts(facts: FactsDraft): FactsProblem[] {
  const problems: FactsProblem[] = []
  const amount = readSingle(facts.yield.amount, 'an amount')
  if (!amount.ok) problems.push({ field: 'yield.amount', message: amount.message })
  const to = readSingle(facts.yield.amountTo, 'a higher amount')
  if (!to.ok) problems.push({ field: 'yield.amountTo', message: to.message })
  else if (to.value && amount.ok && !amount.value) problems.push({ field: 'yield.amountTo', message: 'Enter the first amount as well, or leave this empty.' })
  else if (to.value && amount.ok && amount.value && compare(to.value, amount.value) <= 0)
    problems.push({ field: 'yield.amountTo', message: 'Enter an amount above the first one, or leave it empty.' })
  if (facts.yield.unit.trim().length > UNIT_MAX_LENGTH)
    problems.push({ field: 'yield.unit', message: `Keep the unit to ${UNIT_MAX_LENGTH} characters or fewer.` })

  for (const [field, label] of timeFields)
    if (!readMinutes(facts[field]).ok)
      problems.push({ field, message: `Enter the ${label} as whole minutes from 1 to ${MINUTES_MAX}, or leave it empty.` })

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
  const amount = readSingle(facts.yield.amount, '')
  const to = readSingle(facts.yield.amountTo, '')
  const lo = amount.ok ? amount.value : null
  const hi = to.ok && lo ? to.value : null
  const unit = facts.yield.unit.trim()
  const body: FactsBody = {}
  if (lo || unit) {
    body.yield = { amount: lo ? toFraction(lo) : null, amountTo: hi ? toFraction(hi) : null, unit: unit || null }
  }
  for (const [field] of timeFields) {
    const minutes = readMinutes(facts[field])
    if (minutes.ok && minutes.minutes !== null) body[field] = minutes.minutes
  }
  const notes = listFilledNotes(facts.notes).map((note) => note.text.trim())
  if (notes.length > 0) body.notes = notes
  if (facts.tags.length > 0) body.tags = [...facts.tags]
  return body
}
