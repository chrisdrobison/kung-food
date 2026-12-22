<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { Fraction, NewPlannedMeal, PlannedMealDetail, WeekPlanDetail } from '@/api'
import { parseScaleFraction, formatScaleText } from '@/features/cookLog/cookLog'
import { parseScale } from '@/features/recipe/recipeModel'
import { formatFactor } from '@/features/recipe/servings'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { findLeftoverSources } from './plannedMeals'
import { formatDayInWords, listWeekDays } from './weekDates'

const props = defineProps<{
  week: WeekPlanDetail
  /** The meal the leftovers are of, when it is already chosen. */
  source?: PlannedMealDetail
  /** The day they are for, when it is already chosen. */
  day?: string
  /** Whether the meal was kept. */
  add: (meal: NewPlannedMeal) => Promise<boolean>
}>()
const open = defineModel<boolean>('open', { default: false })

const chosen = ref<PlannedMealDetail | undefined>(props.source)
const day = ref(props.day ?? '')
const scaleInput = ref('')
const keep = ref(false)
const scaleError = ref<string | undefined>()
const working = ref(false)

const sources = computed(() => (props.day ? findLeftoverSources(props.week.meals, props.day) : []))
const days = computed(() => (chosen.value ? listWeekDays(props.week.week).filter((date) => date >= chosen.value!.day) : []))
const dayOptions = computed(() => days.value.map((date) => ({ label: formatDayInWords(date), value: date })))

const nowText = computed(() => (chosen.value ? formatScaleText(chosen.value.scale) : '1'))
const nowWords = computed(() => formatFactor(parseScale(nowText.value)))
const typed = computed(() => parseScaleFraction(scaleInput.value))
const typedWords = computed(() => (typed.value ? formatFactor(parseScale(`${typed.value.numerator}/${typed.value.denominator}`)) : null))
const title = computed(() => {
  if (!chosen.value) return `Leftovers on ${formatDayInWords(day.value)}`
  return props.day ? `Leftovers of ${chosen.value.title} on ${formatDayInWords(day.value)}` : `Leftovers of ${chosen.value.title}`
})
const sourceName = computed(() => `${chosen.value?.title ?? ''} on ${chosen.value ? formatDayInWords(chosen.value.day) : ''}`)

/** Doubles the scale exactly. */
function doubleScale(scale: Fraction) {
  return formatScaleText({ numerator: Number(scale.numerator) * 2, denominator: Number(scale.denominator) })
}

function choose(meal: PlannedMealDetail) {
  chosen.value = meal
  scaleInput.value = doubleScale(meal.scale)
  keep.value = false
  scaleError.value = undefined
  if (!props.day) day.value = days.value.find((date) => date > meal.day) ?? meal.day
}

watch([scaleInput, keep], () => (scaleError.value = undefined), { flush: 'sync' })

watch(
  open,
  (now) => {
    if (now && props.source) choose(props.source)
  },
  { immediate: true },
)

async function submit() {
  if (working.value || !chosen.value) return
  scaleError.value = undefined
  if (!keep.value && !typed.value) {
    scaleError.value = 'Enter the scale as a whole number or a fraction, such as 2 or 3/2.'
    return
  }
  working.value = true
  try {
    const meal: NewPlannedMeal = { day: day.value, kind: 'Leftovers', leftoversOf: chosen.value.id }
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
    :title="title"
  >
    <div v-if="!chosen" class="space-y-3" data-plan-leftovers-sources>
      <ul class="grid gap-2">
        <li v-for="meal in sources" :key="meal.id">
          <AppButton
            variant="secondary"
            class="w-full justify-start!"
            :label="`${meal.title} on ${formatDayInWords(meal.day)}`"
            :data-meal-id="meal.id"
            data-plan-leftovers-source
            @click="choose(meal)"
          />
        </li>
      </ul>
    </div>
    <form v-else id="plan-leftovers-form" class="space-y-4" data-plan-leftovers-form novalidate @submit.prevent="submit">
      <AppSelect v-if="!props.day" v-model="day" label="Eat them on" :options="dayOptions" name="day" data-plan-leftovers-day />
      <div v-if="!keep">
        <AppField v-model="scaleInput" label="New scale" name="scale" :error="scaleError" autocomplete="off" data-plan-leftovers-scale />
        <p v-if="typedWords" class="mt-1 text-sm text-ink-muted" data-plan-leftovers-says>{{ sourceName }} will be changed to {{ typedWords }}.</p>
      </div>
      <AppCheckbox v-model="keep" :label="`Leave the scale as it is (${nowWords})`" data-plan-leftovers-keep-scale />
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <AppButton v-if="chosen" type="submit" form="plan-leftovers-form" label="Plan leftovers" :loading="working" data-plan-leftovers-confirm />
    </template>
  </AppDialog>
</template>
