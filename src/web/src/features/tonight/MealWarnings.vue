<script setup lang="ts">
import { computed } from 'vue'
import type { RecipeFoodConflictDetail } from '@/api'
import { listShortWarnings } from './tonight'

const props = defineProps<{ conflicts: readonly RecipeFoodConflictDetail[] }>()

const warnings = computed(() => listShortWarnings(props.conflicts))
</script>

<template>
  <span
    v-for="warning in warnings"
    :key="warning.key"
    class="block text-sm break-words"
    :class="warning.allergy ? 'font-semibold text-tone-bad-ink' : 'text-tone-caution-ink'"
    data-meal-warning
  >
    <span v-if="warning.allergy" class="sr-only">Allergy. </span>{{ warning.text }}
  </span>
</template>
