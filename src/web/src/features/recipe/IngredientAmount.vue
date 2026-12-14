<script setup lang="ts">
import { computed } from 'vue'
import { estimateWords, ingredientShown, type Ingredient, type UnitView, type WeightUnit } from './recipeView'
import type { Ratio } from '@/kitchen'

const props = defineProps<{ ingredient: Ingredient; factor: Ratio; units: UnitView; weightUnit?: WeightUnit }>()
const shown = computed(() => ingredientShown(props.ingredient, props.factor, props.units, props.weightUnit))
</script>

<template>
  <span v-if="shown.estimate" role="img" :aria-label="estimateWords(shown.text)" data-weight-estimate>{{ shown.text }}</span>
  <span v-else>{{ shown.text }}</span>
</template>
