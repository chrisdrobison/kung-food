<script setup lang="ts">
import { computed } from 'vue'
import type { Ratio } from '@/kitchen'
import AppStepper from '@/ui/AppStepper.vue'
import type { RecipeYield } from './recipeView'
import { readServings, servingsInputText, servingsLabel, servingsUnit, stepServings } from './servings'

const props = defineProps<{ recipeYield: RecipeYield; servings: Ratio }>()
const emit = defineEmits<{ set: [servings: Ratio] }>()

const fewer = computed(() => stepServings(props.servings, -1))
const more = computed(() => stepServings(props.servings, 1))

function set(text: string) {
  const servings = readServings(text)
  if (servings) emit('set', servings)
}

/** Applies a typed whole number at once; other text waits for blur. */
const typed = (text: string) => /^\d+$/.test(text.trim()) && set(text)
</script>

<template>
  <AppStepper
    name="servings"
    :label="servingsLabel(recipeYield)"
    :unit="servingsUnit(recipeYield, servings)"
    :value="servingsInputText(servings)"
    :fewer-disabled="fewer === null"
    data-servings
    @fewer="fewer && emit('set', fewer)"
    @more="more && emit('set', more)"
    @typed="typed"
    @commit="set"
  />
</template>
