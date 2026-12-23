<script setup lang="ts">
import type { RecipeListVerdictDetail } from '@/api'
import VerdictMark from './VerdictMark.vue'
import { chooseTone, type Person } from './verdicts'

defineProps<{ verdicts: readonly RecipeListVerdictDetail[]; people: readonly Person[] }>()
</script>

<template>
  <ul class="mt-1.5 flex flex-wrap gap-x-3 gap-y-1" data-verdicts>
    <li v-for="verdict in verdicts" :key="verdict.eaterId" class="flex" :data-verdict="verdict.verdict">
      <VerdictMark :name="verdict.eaterName" :verdict="verdict.verdict" :tone="chooseTone(people, verdict.eaterId)" />
    </li>
  </ul>
</template>
