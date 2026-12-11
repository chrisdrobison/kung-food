<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { Fraction, NewPlannedMeal, PlannedMealDetail, WeekPlanDetail } from '@/api'
import { fractionOfScale, scaleText } from '@/features/cookLog/cookLog'
import { parseScale } from '@/features/recipe/recipeView'
import { factorWords } from '@/features/recipe/servings'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { sourcesFor } from './plannedMeals'
import { dayInWords, weekDays } from './weekDates'

const props = defineProps<{
  week: WeekPlanDetail
  /** The meal the leftovers are of, when it is already chosen. */
  source?: PlannedMealDetail
  /** The day they are for, when it is already chosen. */
  day?: string
  /** Whether the meal was kept. */
  add: (meal: NewPlannedMeal) => Promise<boolean>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const chosen = ref<PlannedMealDetail | undefined>(props.source)
const day = ref(props.day ?? '')
const scaleInput = ref('')
const keep = ref(false)
const scaleError = ref<string | undefined>()
const working = ref(false)

const sources = computed(() => (props.day ? sourcesFor(props.week.meals, props.day) : []))
const days = computed(() => (chosen.value ? weekDays(props.week.week).filter((date) => date >= chosen.value!.day) : []))
const dayOptions = computed(() => days.value.map((date) => ({ label: dayInWords(date), value: date })))

const nowText = computed(() => (chosen.value ? scaleText(chosen.value.scale) : '1'))
const nowWords = computed(() => factorWords(parseScale(nowText.value)))
const typed = computed(() => fractionOfScale(scaleInput.value))
const typedWords = computed(() => (typed.value ? factorWords(parseScale(`${typed.value.numerator}/${typed.value.denominator}`)) : null))
const sourceName = computed(() => `${chosen.value?.title ?? ''} on ${chosen.value ? dayInWords(chosen.value.day) : ''}`)

// Twice the scale now, exactly.
function twice(scale: Fraction) {
  return scaleText({ numerator: Number(scale.numerator) * 2, denominator: Number(scale.denominator) })
}

function choose(meal: PlannedMealDetail) {
  chosen.value = meal
  scaleInput.value = twice(meal.scale)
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
    title="Plan leftovers"
    :description="chosen ? `Leftovers of ${chosen.title} on ${dayInWords(day)}.` : `Leftovers on ${dayInWords(day)}. Choose the meal they are of.`"
  >
    <div v-if="!chosen" class="space-y-3" data-plan-leftovers-sources>
      <ul class="grid gap-2">
        <li v-for="meal in sources" :key="meal.id">
          <AppButton
            variant="secondary"
            class="w-full justify-start!"
            :label="`${meal.title} on ${dayInWords(meal.day)}`"
            :data-meal-id="meal.id"
            data-plan-leftovers-source
            @click="choose(meal)"
          />
        </li>
      </ul>
      <p class="text-sm text-ink-muted" data-plan-leftovers-hint>Leftovers can be planned for a meal earlier in the same week.</p>
    </div>
    <form v-else id="plan-leftovers-form" class="space-y-4" data-plan-leftovers-form novalidate @submit.prevent="submit">
      <AppSelect v-if="!props.day" v-model="day" label="Eat them on" :options="dayOptions" name="day" data-plan-leftovers-day />
      <p data-plan-leftovers-now>{{ sourceName }} is at {{ nowWords }} now.</p>
      <div v-if="!keep">
        <AppField v-model="scaleInput" label="New scale" name="scale" :error="scaleError" autocomplete="off" data-plan-leftovers-scale />
        <p v-if="typedWords" class="mt-1 text-sm text-ink-muted" data-plan-leftovers-says>{{ sourceName }} will be changed to {{ typedWords }}.</p>
      </div>
      <p v-else class="text-sm text-ink-muted" data-plan-leftovers-says>{{ sourceName }} stays at {{ nowWords }}.</p>
      <AppCheckbox v-model="keep" label="Leave the scale as it is" data-plan-leftovers-keep-scale />
      <AppAlert v-if="problem" data-plan-problem>{{ problem }}</AppAlert>
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <AppButton v-if="chosen" type="submit" form="plan-leftovers-form" label="Plan leftovers" :loading="working" data-plan-leftovers-confirm />
    </template>
  </AppDialog>
</template>
