<script setup lang="ts">
import { computed, ref } from 'vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import { equals } from '@/kitchen'
import AppButton from '@/ui/AppButton.vue'
import ScaleFromIngredientDialog from './ScaleFromIngredientDialog.vue'
import ScaleToPanDialog from './ScaleToPanDialog.vue'
import ServingsStepper from './ServingsStepper.vue'
import { parseScale, scaleOptions } from './recipeModel'
import { formatFactor } from './servings'
import { useScaling, type Scalable } from './useScaling'

const props = defineProps<Scalable & { large?: boolean; portal?: string }>()
const scale = defineModel<string>({ required: true })

const fromOpen = ref(false)
const panOpen = ref(false)

const { factor, servings, lines, recipePan, setFactor, setServings } = useScaling(props, scale)

// A factor that none of the choices stands for leaves them all unselected; the servings field shows it, and without one the words do.
const choice = computed({
  get: () => scaleOptions.find((option) => equals(parseScale(option.value), factor.value))?.value,
  set: (value) => {
    if (value) scale.value = value
  },
})

const words = computed(() => (!servings.value && choice.value === undefined ? formatFactor(factor.value) : null))
</script>

<template>
  <div class="grid grid-cols-[minmax(0,1fr)] gap-3">
    <ServingsStepper v-if="recipeYield && servings" :recipe-yield="recipeYield" :servings="servings" @set="setServings" />
    <AppSegmentedControl v-model="choice" label="Scale" :options="scaleOptions" :large="large" />
    <p v-if="words" class="text-sm text-ink-muted" data-scale-words>Scaled by {{ words }}</p>
    <div v-if="lines.length || recipePan" class="flex flex-wrap gap-2">
      <template v-if="lines.length">
        <AppButton class="flex-auto" variant="secondary" label="Scale from what you have" data-scale-from @click="fromOpen = true" />
        <ScaleFromIngredientDialog v-model:open="fromOpen" :lines="lines" :portal="portal" @scale="setFactor" />
      </template>
      <template v-if="recipePan">
        <AppButton class="flex-auto" variant="secondary" label="Scale to your pan" data-scale-to-pan @click="panOpen = true" />
        <ScaleToPanDialog v-model:open="panOpen" :recipe-pan="recipePan" :portal="portal" @scale="setFactor" />
      </template>
    </div>
  </div>
</template>
