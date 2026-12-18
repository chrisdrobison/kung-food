<script setup lang="ts">
import { computed, ref } from 'vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import { equals, ratioToString, servingsFactor, type Ratio } from '@/kitchen'
import AppButton from '@/ui/AppButton.vue'
import ScaleFromIngredientDialog from './ScaleFromIngredientDialog.vue'
import ServingsStepper from './ServingsStepper.vue'
import { parseScale, scaleOptions, type IngredientGroup, type RecipeYield } from './recipeView'
import { anchorLines } from './scaleFromIngredient'
import { factorWords, servingsAt, servingsBase, servingsLabel } from './servings'

const props = defineProps<{ recipeYield?: RecipeYield; groups?: IngredientGroup[]; large?: boolean; portal?: string }>()
const scale = defineModel<string>({ required: true })

const fromOpen = ref(false)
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
    <div v-if="lines.length">
      <AppButton variant="quiet" label="Scale from what you have" data-scale-from @click="fromOpen = true" />
      <ScaleFromIngredientDialog v-model:open="fromOpen" :lines="lines" :portal="portal" @scale="(value) => (scale = ratioToString(value))" />
    </div>
  </div>
</template>
