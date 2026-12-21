<script setup lang="ts">
import { computed, ref } from 'vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import { equals, ratioToString, servingsFactor, type Ratio } from '@/kitchen'
import AppButton from '@/ui/AppButton.vue'
import ScaleFromIngredientDialog from './ScaleFromIngredientDialog.vue'
import ScaleToPanDialog from './ScaleToPanDialog.vue'
import ServingsStepper from './ServingsStepper.vue'
import { panInSteps, panText } from './panReader'
import { parseScale, scaleOptions, type IngredientGroup, type RecipeYield, type StepGroup } from './recipeView'
import { anchorLines } from './scaleFromIngredient'
import { factorWords, servingsAt, servingsBase, servingsLabel } from './servings'

const props = defineProps<{ recipeYield?: RecipeYield; groups?: IngredientGroup[]; stepGroups?: StepGroup[]; large?: boolean; portal?: string }>()
const scale = defineModel<string>({ required: true })

const fromOpen = ref(false)
const panOpen = ref(false)
const recipePan = computed(() => {
  const pan = panInSteps((props.stepGroups ?? []).flatMap((group) => group.steps.map((step) => step.text)))
  return pan ? panText(pan) : null
})
const lines = computed(() => anchorLines(props.groups ?? []))

const factor = computed(() => parseScale(scale.value))
const base = computed(() => servingsBase(props.recipeYield))
const servings = computed(() => (base.value ? servingsAt(base.value, factor.value) : null))

// A factor that none of the choices stands for leaves them all unselected; the servings field shows it, and without one the words do.
const choice = computed({
  get: () => scaleOptions.find((option) => equals(parseScale(option.value), factor.value))?.value,
  set: (value) => {
    if (value) scale.value = value
  },
})

const words = computed(() => (!servings.value && choice.value === undefined ? factorWords(factor.value) : null))

function setServings(wanted: Ratio) {
  scale.value = ratioToString(servingsFactor(base.value!, wanted))
}
</script>

<template>
  <div class="grid gap-3">
    <ServingsStepper v-if="recipeYield && servings" :label="servingsLabel(recipeYield)" :servings="servings" @set="setServings" />
    <AppSegmentedControl v-model="choice" label="Scale" :options="scaleOptions" :large="large" />
    <p v-if="words" class="text-sm text-ink-muted" data-scale-words>Scaled by {{ words }}</p>
    <div v-if="lines.length || recipePan" class="flex flex-wrap gap-2">
      <template v-if="lines.length">
        <AppButton class="flex-auto" variant="secondary" label="Scale from what you have" data-scale-from @click="fromOpen = true" />
        <ScaleFromIngredientDialog v-model:open="fromOpen" :lines="lines" :portal="portal" @scale="(value) => (scale = ratioToString(value))" />
      </template>
      <template v-if="recipePan">
        <AppButton class="flex-auto" variant="secondary" label="Scale to your pan" data-scale-to-pan @click="panOpen = true" />
        <ScaleToPanDialog v-model:open="panOpen" :recipe-pan="recipePan" :portal="portal" @scale="(value) => (scale = ratioToString(value))" />
      </template>
    </div>
  </div>
</template>
