<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { CookLogEntryDetail, CookLogVerdictKind, CookLogVerdictRequest, EaterSummary } from '@/api'
import { factorWords } from '@/features/recipe/servings'
import { parseScale } from '@/features/recipe/recipeView'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppSheet from '@/ui/AppSheet.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import { NOTE_MAX_LENGTH, VERDICT_NOTE_MAX_LENGTH, fractionOfScale, scaleText, todayLocal, verdictOptions } from './cookLog'
import { changeCook, failureMessage, loadEaters, recordCook } from './cookLogSource'

const props = defineProps<{ recipeId: string; scale: string; entry?: CookLogEntryDetail; portal?: string }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ saved: [] }>()

interface Row {
  id: string
  name: string
  verdict: string
  note: string
}

const choices = [{ label: 'No verdict', value: '' }, ...verdictOptions]

const date = ref(todayLocal())
const today = ref(todayLocal())
const scaleInput = ref('1')
const note = ref('')
const rows = ref<Row[]>([])
const loadingEaters = ref(false)
const working = ref(false)
const problem = ref<string | null>(null)
const dateError = ref<string | undefined>()
const scaleError = ref<string | undefined>()
const noteError = ref<string | undefined>()

const scaleWords = computed(() => {
  const fraction = fractionOfScale(scaleInput.value)
  return fraction ? factorWords(parseScale(`${fraction.numerator}/${fraction.denominator}`)) : null
})

async function prepare() {
  problem.value = null
  dateError.value = scaleError.value = noteError.value = undefined
  today.value = todayLocal()
  date.value = props.entry?.cookedOn ?? today.value
  scaleInput.value = props.entry ? scaleText(props.entry.scale) : props.scale
  note.value = props.entry?.note ?? ''
  const held = new Map((props.entry?.verdicts ?? []).map((verdict) => [verdict.eaterId, verdict]))
  rows.value = []
  loadingEaters.value = true
  let eaters: EaterSummary[] = []
  try {
    eaters = await loadEaters()
  } catch (error) {
    problem.value = failureMessage(error)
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
  rows.value = [...roster, ...former]
}

watch(
  open,
  (now) => {
    if (now) void prepare()
  },
  { immediate: true },
)

async function save() {
  if (working.value) return
  problem.value = null
  dateError.value = scaleError.value = noteError.value = undefined
  const fraction = fractionOfScale(scaleInput.value)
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
  const body = { cookedOn: date.value, scale: fraction, note: note.value.trim() || null, verdicts }
  working.value = true
  try {
    if (props.entry) await changeCook(props.recipeId, props.entry.id, body)
    else await recordCook(props.recipeId, body)
    open.value = false
    emit('saved')
  } catch (error) {
    problem.value = failureMessage(error)
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppSheet v-model:open="open" :title="entry ? 'Change this cook' : 'I cooked this'" :portal="portal">
    <form class="space-y-4" data-cook-log-form novalidate @submit.prevent="save">
      <AppField v-model="date" label="Date cooked" type="date" :max="today" name="cooked-on" :error="dateError" required />
      <div>
        <AppField v-model="scaleInput" label="Scale" name="cook-scale" inputmode="decimal" autocomplete="off" :error="scaleError" />
        <p v-if="scaleWords" class="mt-1 text-sm text-ink-muted" data-cook-scale-words>Scaled {{ scaleWords }}</p>
      </div>
      <AppTextarea v-model="note" label="Note" name="cook-note" :rows="2" :error="noteError" />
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
          compact
          :hint="`At most ${VERDICT_NOTE_MAX_LENGTH} characters`"
        />
      </fieldset>
      <AppAlert v-if="problem">{{ problem }}</AppAlert>
      <div class="flex flex-wrap justify-end gap-3">
        <AppButton variant="secondary" label="Cancel" :disabled="working" @click="open = false" />
        <AppButton type="submit" :label="entry ? 'Save changes' : 'Save'" :loading="working" data-cook-log-save />
      </div>
    </form>
  </AppSheet>
</template>
