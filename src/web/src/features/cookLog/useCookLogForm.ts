import { reactive, ref, watch } from 'vue'
import { ApiProblem } from '@/api'
import type { CookLogEntryDetail, CookLogPlannedMeal, CookLogVerdictKind, CookLogVerdictRequest, EaterDetail, Fraction, PantryUseRowDetail } from '@/api'
import { loadRecipeUse } from '@/features/pantry/pantrySource'
import { getTodayDate } from '@/features/planning/weekDates'
import { useErrorToast } from '@/ui/useErrorToast'
import { NOTE_MAX_LENGTH, parseScaleFraction, formatScaleText } from './cookLog'
import { saveCookLogChange, getFailureMessage, loadEaters, recordCook } from './cookLogSource'

/** The cook being added or changed. `cookedOn`, `eaterIds` and `plannedMeal` are for recording a planned meal. */
export interface CookFormTarget {
  recipeId: string
  scale: string
  entry?: CookLogEntryDetail
  cookedOn?: string
  eaterIds?: string[]
  plannedMeal?: CookLogPlannedMeal
}

export interface VerdictRow {
  id: string
  name: string
  verdict: string
  note: string
  /** Whether the verdict's note has its field. */
  noted: boolean
}

export type CookLogForm = ReturnType<typeof useCookLogForm>

/** Whether the planned meal a cook named was removed while cooking. */
const isMealGone = (error: unknown) => error instanceof ApiProblem && error.status === 404 && !!error.type?.endsWith(':no-such-planned-meal')

/** What the "How was it?" form holds, and how it is filled and saved. */
export function useCookLogForm(readTarget: () => CookFormTarget) {
  const date = ref(getTodayDate())
  const today = ref(getTodayDate())
  const scaleInput = ref('1')
  const note = ref('')
  const rows = ref<VerdictRow[]>([])
  const others = ref<VerdictRow[]>([])
  const addedEater = ref('')
  const loadingEaters = ref(false)
  const working = ref(false)
  const problem = ref<string | null>(null)
  useErrorToast(problem)
  const dateError = ref<string | undefined>()
  const scaleError = ref<string | undefined>()
  const noteError = ref<string | undefined>()
  let latestPreparation = 0

  /** Fills the form for the target; when it is called again before the household is read, only the last call fills the rows. */
  async function prepare() {
    const preparation = ++latestPreparation
    const target = readTarget()
    problem.value = null
    dateError.value = scaleError.value = noteError.value = undefined
    today.value = getTodayDate()
    date.value = target.entry?.cookedOn ?? target.cookedOn ?? today.value
    scaleInput.value = target.entry ? formatScaleText(target.entry.scale) : target.scale
    note.value = target.entry?.note ?? ''
    const held = new Map((target.entry?.verdicts ?? []).map((verdict) => [verdict.eaterId, verdict]))
    rows.value = []
    others.value = []
    addedEater.value = ''
    loadingEaters.value = true
    let eaters: EaterDetail[] = []
    try {
      eaters = await loadEaters()
    } catch (error) {
      if (preparation === latestPreparation) problem.value = getFailureMessage(error)
    }
    if (preparation !== latestPreparation) return
    loadingEaters.value = false
    const buildRow = (id: string, name: string): VerdictRow => {
      const verdict = held.get(id)
      return { id, name, verdict: verdict?.verdict ?? '', note: verdict?.note ?? '', noted: !!verdict?.note }
    }
    const roster = eaters.map((eater) => buildRow(eater.id, eater.name))
    const known = new Set(roster.map((row) => row.id))
    const former = [...held.values()].filter((verdict) => !known.has(verdict.eaterId)).map((verdict) => buildRow(verdict.eaterId, verdict.eaterName))
    const shown = target.eaterIds ? roster.filter((row) => target.eaterIds!.includes(row.id)) : roster
    others.value = roster.filter((row) => !shown.includes(row))
    rows.value = [...shown, ...former]
  }

  watch(addedEater, (id) => {
    const row = others.value.find((other) => other.id === id)
    if (!row) return
    rows.value = [...rows.value, row]
    others.value = others.value.filter((other) => other !== row)
    addedEater.value = ''
  })

  /** What the pantry might hold after this cook; nothing when there is none to propose or it cannot be read. */
  async function readUse(recipeId: string, scale: Fraction): Promise<PantryUseRowDetail[]> {
    try {
      return (await loadRecipeUse(recipeId, scale)).rows
    } catch {
      return []
    }
  }

  /** Saves the cook and calls `onSaved`; answers with what is left to ask about, or null when nothing was saved. */
  async function save(onSaved: () => void): Promise<PantryUseRowDetail[] | null> {
    if (working.value || loadingEaters.value) return null
    const { recipeId, entry, plannedMeal } = readTarget()
    problem.value = null
    dateError.value = scaleError.value = noteError.value = undefined
    const fraction = parseScaleFraction(scaleInput.value)
    if (!date.value) dateError.value = 'Choose the date you cooked it.'
    else if (date.value > today.value) dateError.value = 'A recipe cannot have been cooked in the future.'
    if (!fraction) scaleError.value = 'Enter the scale as a whole number or a fraction, such as 2 or 1/2.'
    if (note.value.length > NOTE_MAX_LENGTH) noteError.value = `A note is at most ${NOTE_MAX_LENGTH} characters.`
    if (dateError.value || scaleError.value || noteError.value || !fraction) return null
    const verdicts: CookLogVerdictRequest[] = rows.value
      .filter((row) => row.verdict !== '')
      .map((row) => ({ eaterId: row.id, verdict: row.verdict as CookLogVerdictKind, ...(row.note.trim() ? { note: row.note.trim() } : {}) }))
    const body = {
      cookedOn: date.value,
      scale: fraction,
      note: note.value.trim() || null,
      verdicts,
      ...(plannedMeal && !entry ? { plannedMeal } : {}),
    }
    working.value = true
    try {
      if (entry) {
        await saveCookLogChange(recipeId, entry.id, body)
        onSaved()
        return []
      }
      try {
        await recordCook(recipeId, body)
      } catch (error) {
        if (!isMealGone(error)) throw error
        await recordCook(recipeId, { ...body, plannedMeal: undefined })
      }
      onSaved()
      return await readUse(recipeId, fraction)
    } catch (error) {
      problem.value = getFailureMessage(error)
      return null
    } finally {
      working.value = false
    }
  }

  return reactive({ date, today, scaleInput, note, rows, others, addedEater, loadingEaters, working, dateError, scaleError, noteError, prepare, save })
}
