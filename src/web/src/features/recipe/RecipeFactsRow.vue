<script setup lang="ts">
import { computed } from 'vue'
import type { Ratio } from '@/kitchen'
import type { Recipe } from './recipeView'
import { formatMinutes, timeFacts, yieldFact } from './servings'

const props = defineProps<{ recipe: Recipe; factor: Ratio }>()

const facts = computed(() => {
  const rows: { key: string; label: string; text: string; derived?: boolean }[] = []
  if (props.recipe.yield) {
    const shown = yieldFact(props.recipe.yield, props.factor)
    if (shown.text) rows.push({ key: 'yield', ...shown })
  }
  for (const time of timeFacts(props.recipe))
    rows.push({ key: time.key, label: time.label, text: formatMinutes(time.minutes), derived: time.derived })
  return rows
})
</script>

<template>
  <dl v-if="facts.length > 0" class="mt-3 flex flex-wrap gap-x-6 gap-y-2" data-recipe-facts>
    <div v-for="fact in facts" :key="fact.key" :data-fact="fact.key" class="min-w-0">
      <dt class="text-sm text-ink-muted">{{ fact.label }}</dt>
      <dd class="font-medium tabular-nums">{{ fact.text }}</dd>
    </div>
  </dl>
</template>
