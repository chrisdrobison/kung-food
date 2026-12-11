<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { Fraction, PlannedEaterDetail, PlannedMealDetail } from '@/api'
import { fractionOfScale, scaleText } from '@/features/cookLog/cookLog'
import { factorWords } from '@/features/recipe/servings'
import { parseScale } from '@/features/recipe/recipeView'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { mealName } from './plannedMeals'


const noteMaxLength = 200

const props = defineProps<{
  meal: PlannedMealDetail
  eaters: PlannedEaterDetail[]
  save: (changes: { scale: Fraction; eaterIds: string[]; note: string | null }) => Promise<boolean>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const scaleInput = ref('1')
const note = ref('')
const eating = ref<Record<string, boolean>>({})
const working = ref(false)
const scaleError = ref<string | undefined>()
const noteError = ref<string | undefined>()

const isRecipe = computed(() => props.meal.kind === 'Recipe')
const nobody = computed(() => props.eaters.every((eater) => !eating.value[eater.id]))
const scaleWords = computed(() => {
  const fraction = fractionOfScale(scaleInput.value)
  return fraction ? factorWords(parseScale(`${fraction.numerator}/${fraction.denominator}`)) : null
})

watch(
  open,
  (now) => {
    if (!now) return
    scaleInput.value = scaleText(props.meal.scale)
    note.value = props.meal.note ?? ''
    eating.value = Object.fromEntries(props.eaters.map((eater) => [eater.id, props.meal.eaterIds.includes(eater.id)]))
    scaleError.value = noteError.value = undefined
  },
  { immediate: true },
)

async function submit() {
  if (working.value) return
  scaleError.value = noteError.value = undefined
  const fraction = isRecipe.value ? fractionOfScale(scaleInput.value) : props.meal.scale
  if (!fraction) scaleError.value = 'Enter the scale as a whole number or a fraction, such as 2 or 1/2.'
  if (note.value.length > noteMaxLength) noteError.value = `A note is at most ${noteMaxLength} characters.`
  if (!fraction || noteError.value) return
  working.value = true
  try {
    const kept = await props.save({
      scale: fraction,
      eaterIds: props.eaters.filter((eater) => eating.value[eater.id]).map((eater) => eater.id),
      note: note.value.trim() || null,
    })
    if (kept) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" title="Change this meal" :description="mealName(meal)">
    <form id="plan-edit-form" class="space-y-4" data-plan-edit-form novalidate @submit.prevent="submit">
      <div v-if="isRecipe">
        <AppField v-model="scaleInput" label="Scale" name="scale" :error="scaleError" data-plan-edit-scale />
        <p v-if="scaleWords" class="mt-1 text-sm text-ink-muted">Scaled by {{ scaleWords }}</p>
      </div>
      <fieldset class="space-y-1">
        <legend class="text-base font-medium">Who is eating</legend>
        <AppCheckbox v-for="eater in eaters" :key="eater.id" v-model="eating[eater.id]" :label="eater.name" data-plan-edit-eater />
        <p v-if="nobody" class="text-error" role="alert">Choose at least one eater.</p>
      </fieldset>
      <AppField v-model="note" label="Note" name="note" :error="noteError" autocomplete="off" data-plan-edit-note />
      <AppAlert v-if="problem" data-plan-problem>{{ problem }}</AppAlert>
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <AppButton type="submit" form="plan-edit-form" label="Save" :loading="working" :disabled="nobody" data-plan-edit-save />
    </template>
  </AppDialog>
</template>
