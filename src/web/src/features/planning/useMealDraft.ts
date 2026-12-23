import { onBeforeUnmount, shallowRef, watch } from 'vue'
import type { Fraction, PlannedMealDetail } from '@/api'
import { getMonday } from './weekDates'

export interface MealChanges {
  scale: Fraction
  eaterIds: string[]
  note: string | null
}

export interface MealValues {
  scale: Fraction
  eaterIds: string[]
  note: string
}

/** What a change sets, or how it follows from what is there, so two quick presses both count. */
export type MealEdit = Partial<MealValues> | ((values: MealValues) => Partial<MealValues>)

interface Draft {
  mealId: string
  monday: string
  values: MealValues
  dirty: boolean
  saving: number
  timer?: ReturnType<typeof setTimeout>
}

const wait = 500

const readValues = (meal: PlannedMealDetail): MealValues => ({ scale: meal.scale, eaterIds: meal.eaterIds, note: meal.note ?? '' })

/**
 * Who eats, how much and the note of the meal shown, saved together half a second after the last change. Each meal has its own draft,
 * so what was changed on one is never written to another. `save` answers with the meal as kept, or null when the change failed.
 */
export function useMealDraft(readMeal: () => PlannedMealDetail | null, save: (mealId: string, monday: string, changes: MealChanges) => Promise<PlannedMealDetail | null>) {
  const values = shallowRef<MealValues | null>(null)
  let draft: Draft | null = null

  function show(mine: Draft, next: MealValues) {
    mine.values = next
    if (mine === draft) values.value = next
  }

  async function send(mine: Draft) {
    clearTimeout(mine.timer)
    if (!mine.dirty) return
    mine.dirty = false
    mine.saving += 1
    const sent = mine.values
    const kept = await save(mine.mealId, mine.monday, { scale: sent.scale, eaterIds: sent.eaterIds, note: sent.note.trim() || null })
    mine.saving -= 1
    if (mine.dirty || mine.saving > 0) return
    const server = kept ?? readMeal()
    if (server?.id === mine.mealId) show(mine, readValues(server))
  }

  /** Saves at once what is waiting. */
  const flush = () => (draft ? send(draft) : Promise.resolve())

  function change(edit: MealEdit) {
    const mine = draft
    if (!mine) return
    show(mine, { ...mine.values, ...(typeof edit === 'function' ? edit(mine.values) : edit) })
    mine.dirty = true
    clearTimeout(mine.timer)
    mine.timer = setTimeout(() => void send(mine), wait)
  }

  watch(
    readMeal,
    (meal) => {
      if (meal && draft?.mealId === meal.id) {
        if (!draft.dirty && draft.saving === 0) show(draft, readValues(meal))
        return
      }
      void flush()
      draft = meal ? { mealId: meal.id, monday: getMonday(meal.day), values: readValues(meal), dirty: false, saving: 0 } : null
      values.value = draft?.values ?? null
    },
    { immediate: true },
  )
  onBeforeUnmount(() => void flush())

  return { values, change, flush }
}
