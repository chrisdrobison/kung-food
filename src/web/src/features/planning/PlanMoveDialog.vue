<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { PlannedMealDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { allowedPlaces, byPlace, mealName } from './plannedMeals'
import { dayInWords, weekDays } from './weekDates'

const props = defineProps<{
  meal: PlannedMealDetail
  monday: string
  /** Every meal of the week. */
  meals: PlannedMealDetail[]
  place: (day: string, position: number) => Promise<boolean>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const day = ref(props.meal.day)
const position = ref('0')
const working = ref(false)

// Days where no place keeps leftovers after their meal are left out; the server still decides.
const dayOptions = computed(() =>
  weekDays(props.monday)
    .filter((date) => allowedPlaces(props.meal, props.meals, date).length > 0)
    .map((date) => ({ label: dayInWords(date), value: date })),
)

// The meals of the chosen day without this one: the place is counted among them.
const others = computed(() => props.meals.filter((other) => other.day === day.value && other.id !== props.meal.id).sort(byPlace))
const positionOptions = computed(() => {
  const allowed = allowedPlaces(props.meal, props.meals, day.value)
  return [
    { label: others.value.length === 0 ? 'The only meal of the day' : 'First', value: '0' },
    ...others.value.map((other, at) => ({ label: `After ${mealName(other)}`, value: String(at + 1) })),
  ].filter((option) => allowed.includes(Number(option.value)))
})

// The wanted place when the day is chosen, or the nearest one that is allowed.
const nearest = (wanted: number) => {
  const allowed = allowedPlaces(props.meal, props.meals, day.value)
  return String(allowed.includes(wanted) ? wanted : wanted > Math.max(...allowed) ? Math.max(...allowed) : Math.min(...allowed))
}

watch(
  open,
  (now) => {
    if (!now) return
    day.value = props.meal.day
    position.value = String(Number(props.meal.position))
  },
  { immediate: true },
)
watch(day, (now) => {
  position.value = nearest(now === props.meal.day ? Number(props.meal.position) : others.value.length)
})

async function submit() {
  if (working.value) return
  working.value = true
  try {
    if (await props.place(day.value, Number(position.value))) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" title="Move this meal" :description="mealName(meal)">
    <form id="plan-move-form" class="space-y-4" data-plan-move-form @submit.prevent="submit">
      <AppSelect v-model="day" label="Day" :options="dayOptions" name="day" data-plan-move-day />
      <AppSelect v-model="position" label="Place in the day" :options="positionOptions" name="position" data-plan-move-position />
      <AppAlert v-if="problem" data-plan-problem>{{ problem }}</AppAlert>
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <AppButton type="submit" form="plan-move-form" label="Move" :loading="working" data-plan-move-confirm />
    </template>
  </AppDialog>
</template>
