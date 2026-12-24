<script setup lang="ts">
import { formatSpokenEstimate } from '@/features/recipe/recipeModel'
import type { AmountShown } from './shoppingAmount'

defineProps<{ amount: AmountShown }>()
</script>

<template>
  <span v-if="amount.estimate" role="img" :aria-label="formatSpokenEstimate(amount.text)" data-weight-estimate>{{ amount.text }}</span>
  <span v-else>{{ amount.text }}</span>
</template>
