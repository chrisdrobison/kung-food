<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { Fraction, NewPlannedMeal, PlannedMealDetail, WeekPlanDetail } from '@/api'
import { parseScaleFraction, formatScaleText } from '@/features/cookLog/cookLog'
import { parseScale } from '@/features/recipe/recipeModel'
import { formatFactor } from '@/features/recipe/scale/servings'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { formatDayInWords, listWeekDays } from '@/shared/weekDates'

const props = defineProps<{
  week: WeekPlanDetail
  /** The meal the leftovers are of. */
  source: PlannedMealDetail
  /** Whether the meal was kept. */
  add: (meal: NewPlannedMeal) => Promise<boolean>
}>()
const open = defineModel<boolean>('open', { default: false })

const day = ref('')
const scaleInput = ref('')
const keep = ref(false)
const scaleError = ref<string | undefined>()
const working = ref(false)

const days = computed(() => listWeekDays(props.week.week).filter((date) => date >= props.source.day))
const dayOptions = computed(() => days.value.map((date) => ({ label: formatDayInWords(date), value: date })))

const nowText = computed(() => formatScaleText(props.source.scale))
const nowWords = computed(() => formatFactor(parseScale(nowText.value)))
const typed = computed(() => parseScaleFraction(scaleInput.value))
const typedWords = computed(() => (typed.value ? formatFactor(parseScale(`${typed.value.numerator}/${typed.value.denominator}`)) : null))
const sourceName = computed(() => `${props.source.title ?? ''} on ${formatDayInWords(props.source.day)}`)

/** Doubles the scale exactly. */
function doubleScale(scale: Fraction) {
  return formatScaleText({ numerator: Number(scale.numerator) * 2, denominator: Number(scale.denominator) })
}

/** Starts the form at double the source's scale, on the first day after it. */
function startForm() {
  scaleInput.value = doubleScale(props.source.scale)
  keep.value = false
  scaleError.value = undefined
  day.value = days.value.find((date) => date > props.source.day) ?? props.source.day
}

watch([scaleInput, keep], () => (scaleError.value = undefined), { flush: 'sync' })

watch(
  open,
  (now) => {
    if (now) startForm()
  },
  { immediate: true },
)

async function submit() {
  if (working.value) return
  scaleError.value = undefined
  if (!keep.value && !typed.value) {
    scaleError.value = 'Enter the scale as a whole number or a fraction, such as 2 or 3/2.'
    return
  }
  working.value = true
  try {
    const meal: NewPlannedMeal = { day: day.value, kind: 'Leftovers', leftoversOf: props.source.id }
    if (!keep.value) meal.sourceScale = typed.value
    if (await props.add(meal)) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog
    v-model:open="open"
    :title="`Leftovers of ${source.title}`"
  >
    <form id="plan-leftovers-form" class="space-y-4" data-plan-leftovers-form novalidate @submit.prevent="submit">
      <AppSelect v-model="day" label="Eat them on" :options="dayOptions" name="day" data-plan-leftovers-day />
      <div v-if="!keep">
        <AppField v-model="scaleInput" label="New scale" name="scale" :error="scaleError" autocomplete="off" data-plan-leftovers-scale />
        <p v-if="typedWords" class="mt-1 text-sm text-ink-muted" data-plan-leftovers-says>{{ sourceName }} will be changed to {{ typedWords }}.</p>
      </div>
      <AppCheckbox v-model="keep" :label="`Leave the scale as it is (${nowWords})`" data-plan-leftovers-keep-scale />
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <AppButton type="submit" form="plan-leftovers-form" label="Plan leftovers" :loading="working" data-plan-leftovers-confirm />
    </template>
  </AppDialog>
</template>
