<script setup lang="ts">
import type { Rational } from '@/kitchen'
import IngredientAmount from './IngredientAmount.vue'
import { describeShownIngredient, formatIngredientLabel, type Ingredient, type UnitView, type WeightUnit } from './recipeModel'

const props = defineProps<{ lines: Ingredient[]; factor: Rational; units: UnitView; weightUnit: WeightUnit; groupTitles: Map<string, string> }>()
const describeLine = (ingredient: Ingredient) => describeShownIngredient(ingredient, props.factor, props.units, props.weightUnit)
</script>

<template>
  <ul class="space-y-2 text-base" data-step-ingredient-lines>
    <li v-for="ingredient in lines" :key="ingredient.id" class="[overflow-wrap:anywhere]">
      <template v-if="describeLine(ingredient).text"><IngredientAmount class="font-bold tabular-nums" :ingredient="ingredient" :factor="factor" :units="units" :weight-unit="weightUnit" />{{ ' ' }}</template>
      <span>{{ formatIngredientLabel(ingredient) }}</span>{{ ' ' }}
      <span v-if="lines.length > 1 && groupTitles.has(ingredient.id)" class="block text-sm text-ink-muted">{{ groupTitles.get(ingredient.id) }}</span>
      <span v-if="describeLine(ingredient).tasteAdjust" class="block text-sm text-ink-muted">taste and adjust</span>
      <span v-if="describeLine(ingredient).notScaled" class="block text-sm text-ink-muted">not scaled</span>
    </li>
  </ul>
</template>
