<script setup lang="ts">
import { computed } from 'vue'
import type { Rational } from '@/kitchen'
import { formatTimeSince } from '@/features/cookLog/cookLog'
import { getTodayDate } from '@/features/planning/weekDates'
import { useCookLog } from '@/features/cookLog/useCookLog'
import type { Recipe } from './recipeModel'
import { formatMinutes, listTimeFacts, buildYieldFact } from './servings'

const props = defineProps<{ recipe: Recipe; factor: Rational }>()

const { summary } = useCookLog(props.recipe.id)

const facts = computed(() => {
  const rows: { key: string; label: string; text: string; derived?: boolean }[] = []
  if (props.recipe.yield) {
    const shown = buildYieldFact(props.recipe.yield, props.factor)
    if (shown?.text) rows.push({ key: 'yield', ...shown })
  }
  for (const time of listTimeFacts(props.recipe))
    rows.push({ key: time.key, label: time.label, text: formatMinutes(time.minutes), derived: time.derived })
  if (summary.value) rows.push({ key: 'cooked', label: 'Cooked', text: formatTimeSince(summary.value.lastCookedOn, getTodayDate()) })
  return rows
})
</script>

<template>
  <dl v-if="facts.length > 0" class="flex flex-wrap gap-x-4 gap-y-1" data-recipe-facts>
    <div v-for="fact in facts" :key="fact.key" :data-fact="fact.key" class="min-w-0">
      <dt class="inline text-ink-muted">{{ fact.label }}</dt>
      {{ ' ' }}
      <dd class="inline font-medium tabular-nums">{{ fact.text }}</dd>
    </div>
  </dl>
</template>
