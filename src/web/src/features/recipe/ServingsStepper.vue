<script setup lang="ts">
import { computed } from 'vue'
import type { Rational } from '@/kitchen'
import AppStepper from '@/ui/AppStepper.vue'
import type { RecipeYield } from './recipeModel'
import { readServings, formatServingsInput, getServingsLabel, getServingsUnit, stepServings } from './servings'

const props = defineProps<{ recipeYield: RecipeYield; servings: Rational }>()
const emit = defineEmits<{ set: [servings: Rational] }>()

const fewer = computed(() => stepServings(props.servings, -1))
const more = computed(() => stepServings(props.servings, 1))

function set(text: string) {
  const servings = readServings(text)
  if (servings) emit('set', servings)
}

/** Applies a typed whole number at once; other text waits for blur. */
const applyTypedWholeNumber = (text: string) => /^\d+$/.test(text.trim()) && set(text)
</script>

<template>
  <AppStepper
    name="servings"
    :label="getServingsLabel(recipeYield)"
    :unit="getServingsUnit(recipeYield, servings)"
    :value="formatServingsInput(servings)"
    :fewer-disabled="fewer === null"
    data-servings
    @fewer="fewer && emit('set', fewer)"
    @more="more && emit('set', more)"
    @typed="applyTypedWholeNumber"
    @commit="set"
  />
</template>
