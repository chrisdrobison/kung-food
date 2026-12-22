<script setup lang="ts">
import { computed } from 'vue'
import { isCorrectable } from './correctWeight'
import { formatSpokenEstimate, describeShownIngredient, type Ingredient, type UnitView, type WeightUnit } from './recipeModel'
import type { Rational } from '@/kitchen'

const props = defineProps<{ ingredient: Ingredient; factor: Rational; units: UnitView; weightUnit?: WeightUnit; correcting?: boolean }>()
const emit = defineEmits<{ correct: [] }>()
const shown = computed(() => describeShownIngredient(props.ingredient, props.factor, props.units, props.weightUnit))
const name = computed(() => (shown.value.estimate ? formatSpokenEstimate(shown.value.text) : shown.value.text))
const asButton = computed(() => props.correcting && shown.value.weighed && isCorrectable(props.ingredient))
</script>

<template>
  <button
    v-if="asButton"
    type="button"
    class="inline-flex min-h-(--kf-hit) items-center text-left underline decoration-dotted underline-offset-4"
    :aria-label="name"
    aria-haspopup="dialog"
    title="Correct weight"
    data-correct-weight
    :data-weight-estimate="shown.estimate ? '' : undefined"
    @click="emit('correct')"
  >
    {{ shown.text }}
  </button>
  <span v-else-if="shown.estimate" role="img" :aria-label="formatSpokenEstimate(shown.text)" data-weight-estimate>{{ shown.text }}</span>
  <span v-else>{{ shown.text }}</span>
</template>
