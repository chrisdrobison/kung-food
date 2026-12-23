<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { CookLogEntryDetail, CookLogPlannedMeal, CookLogVerdictKind, CookLogVerdictRequest, EaterDetail, Fraction, PantryUseRowDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import PantryUseStep from '@/features/pantry/PantryUseStep.vue'
import { loadRecipeUse } from '@/features/pantry/pantrySource'
import { NOTE_MAX_LENGTH, VERDICT_NOTE_MAX_LENGTH, parseScaleFraction, formatScaleText, verdictOptions } from './cookLog'
import { getTodayDate } from '@/features/planning/weekDates'
import { saveCookLogChange, getFailureMessage, loadEaters, recordCook } from './cookLogSource'

// `cookedOn`, `eaterIds` and `plannedMeal` are for recording a planned meal: they fill in the date and the eaters shown, and name the meal the entry answers.
const props = defineProps<{
  recipeId: string
  scale: string
  entry?: CookLogEntryDetail
  portal?: string
  cookedOn?: string
  eaterIds?: string[]
  plannedMeal?: CookLogPlannedMeal
  /** The panel's title, instead of the one for adding or changing a cook. */
  title?: string
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ saved: [] }>()

interface Row {
  id: string
  name: string
  verdict: string
  note: string
}

const choices = [{ label: 'No verdict', value: '' }, ...verdictOptions]

const date = ref(getTodayDate())
const today = ref(getTodayDate())
const scaleInput = ref('1')
const note = ref('')
const rows = ref<Row[]>([])
const others = ref<Row[]>([])
const addedEater = ref('')
const loadingEaters = ref(false)
const working = ref(false)
const step = ref<'form' | 'use'>('form')
const useRows = ref<PantryUseRowDetail[]>([])
const problem = ref<string | null>(null)
useErrorToast(problem)
const dateError = ref<string | undefined>()
const scaleError = ref<string | undefined>()
const noteError = ref<string | undefined>()

async function prepareForm() {
  step.value = 'form'
  useRows.value = []
  problem.value = null
  dateError.value = scaleError.value = noteError.value = undefined
  today.value = getTodayDate()
  date.value = props.entry?.cookedOn ?? props.cookedOn ?? today.value
  scaleInput.value = props.entry ? formatScaleText(props.entry.scale) : props.scale
  note.value = props.entry?.note ?? ''
  const held = new Map((props.entry?.verdicts ?? []).map((verdict) => [verdict.eaterId, verdict]))
  rows.value = []
  others.value = []
  addedEater.value = ''
  loadingEaters.value = true
  let eaters: EaterDetail[] = []
  try {
    eaters = await loadEaters()
  } catch (error) {
    problem.value = getFailureMessage(error)
  } finally {
    loadingEaters.value = false
  }
  const roster: Row[] = eaters.map((eater) => ({
    id: eater.id,
    name: eater.name,
    verdict: held.get(eater.id)?.verdict ?? '',
    note: held.get(eater.id)?.note ?? '',
  }))
  const known = new Set(roster.map((row) => row.id))
  const former = [...held.values()]
    .filter((verdict) => !known.has(verdict.eaterId))
    .map((verdict) => ({ id: verdict.eaterId, name: verdict.eaterName, verdict: verdict.verdict, note: verdict.note ?? '' }))
  const shown = props.eaterIds ? roster.filter((row) => props.eaterIds!.includes(row.id)) : roster
  others.value = roster.filter((row) => !shown.includes(row))
  rows.value = [...shown, ...former]
}

const otherOptions = computed(() => [
  { label: 'Choose who', value: '' },
  ...others.value.map((row) => ({ label: row.name, value: row.id })),
])

watch(addedEater, (id) => {
  const row = others.value.find((other) => other.id === id)
  if (!row) return
  rows.value = [...rows.value, row]
  others.value = others.value.filter((other) => other !== row)
  addedEater.value = ''
})

watch(
  open,
  (now) => {
    if (now) void prepareForm()
  },
  { immediate: true },
)

/** What the pantry might hold after this cook; nothing when there is none to propose or it cannot be read. */
async function readUse(scale: Fraction): Promise<PantryUseRowDetail[]> {
  try {
    return (await loadRecipeUse(props.recipeId, scale)).rows
  } catch {
    return []
  }
}

async function save() {
  if (working.value) return
  problem.value = null
  dateError.value = scaleError.value = noteError.value = undefined
  const fraction = parseScaleFraction(scaleInput.value)
  if (!date.value) dateError.value = 'Choose the date you cooked it.'
  else if (date.value > today.value) dateError.value = 'A recipe cannot have been cooked in the future.'
  if (!fraction) scaleError.value = 'Enter the scale as a whole number or a fraction, such as 2 or 1/2.'
  if (note.value.length > NOTE_MAX_LENGTH) noteError.value = `A note is at most ${NOTE_MAX_LENGTH} characters.`
  if (dateError.value || scaleError.value || noteError.value || !fraction) return
  const verdicts: CookLogVerdictRequest[] = rows.value
    .filter((row) => row.verdict !== '')
    .map((row) => ({
      eaterId: row.id,
      verdict: row.verdict as CookLogVerdictKind,
      ...(row.note.trim() ? { note: row.note.trim() } : {}),
    }))
  const body = {
    cookedOn: date.value,
    scale: fraction,
    note: note.value.trim() || null,
    verdicts,
    ...(props.plannedMeal && !props.entry ? { plannedMeal: props.plannedMeal } : {}),
  }
  working.value = true
  try {
    if (props.entry) {
      await saveCookLogChange(props.recipeId, props.entry.id, body)
      open.value = false
      emit('saved')
    } else {
      await recordCook(props.recipeId, body)
      emit('saved')
      useRows.value = await readUse(fraction)
      if (useRows.value.length > 0) step.value = 'use'
      else open.value = false
    }
  } catch (error) {
    problem.value = getFailureMessage(error)
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppSidePanel v-model:open="open" :title="step === 'use' ? 'What is left?' : (title ?? (entry ? 'Change this cook' : 'I cooked this'))" :portal="portal">
    <PantryUseStep v-if="step === 'use'" :rows="useRows" :portal="portal" @close="open = false" />
    <form v-else class="space-y-4" data-cook-log-form novalidate @submit.prevent="save">
      <AppField
        v-model="date"
        label="Date cooked"
        type="date"
        :max="today"
        name="cooked-on"
        :error="dateError"
        required
        @update:model-value="dateError = undefined"
      />
      <div>
        <AppField
          v-model="scaleInput"
          label="Scale"
          name="cook-scale"
          inputmode="decimal"
          autocomplete="off"
          :error="scaleError"
          @update:model-value="scaleError = undefined"
        />
      </div>
      <AppTextarea v-model="note" label="Note" name="cook-note" :rows="2" :error="noteError" @update:model-value="noteError = undefined" />
      <p v-if="loadingEaters" class="text-ink-muted">Loading the household…</p>
      <fieldset v-for="row in rows" :key="row.id" class="space-y-2 border-t border-line pt-3" :data-verdict-eater="row.id">
        <legend class="sr-only">{{ row.name }}</legend>
        <AppSelect v-model="row.verdict" :label="`${row.name} thought it was`" :options="choices" :name="`verdict-${row.id}`" />
        <AppField
          v-if="row.verdict !== ''"
          v-model="row.note"
          :label="`Note on ${row.name}'s verdict`"
          :name="`verdict-note-${row.id}`"
          autocomplete="off"
          :hint="`At most ${VERDICT_NOTE_MAX_LENGTH} characters`"
        />
      </fieldset>
      <AppSelect
        v-if="others.length > 0"
        v-model="addedEater"
        label="Add a verdict for someone else"
        :options="otherOptions"
        name="verdict-add-eater"
        data-verdict-add
      />
      <div class="flex flex-wrap justify-end gap-3">
        <AppButton variant="secondary" label="Cancel" :disabled="working" @click="open = false" />
        <AppButton type="submit" :label="entry ? 'Save changes' : 'Save'" :loading="working" data-cook-log-save />
      </div>
    </form>
  </AppSidePanel>
</template>
