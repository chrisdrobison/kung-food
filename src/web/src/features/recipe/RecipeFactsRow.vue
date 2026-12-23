<script setup lang="ts">
import { computed } from 'vue'
import type { Rational } from '@/kitchen'
import { formatTimeSince } from '@/features/cookLog/cookLog'
import { getTodayDate } from '@/features/planning/weekDates'
import { useCookLog } from '@/features/cookLog/useCookLog'
import { useMediaQuery } from '@/ui/useMediaQuery'
import type { Recipe } from './recipeModel'
import { formatMinutes, listTimeFacts, buildYieldFact } from './servings'

const props = defineProps<{ recipe: Recipe; factor: Rational }>()

const { summary } = useCookLog(props.recipe.id)
const roomy = useMediaQuery('(min-width: 40rem)')

const facts = computed(() => {
  const rows: { key: string; label: string; text: string }[] = []
  if (props.recipe.yield) {
    const shown = buildYieldFact(props.recipe.yield, props.factor)
    if (shown?.text) rows.push({ key: 'yield', ...shown })
  }
  const { prepMinutes, cookMinutes } = props.recipe
  const sum = prepMinutes !== undefined && cookMinutes !== undefined ? prepMinutes + cookMinutes : null
  for (const time of listTimeFacts(props.recipe))
    if (time.key !== 'total' || (!time.derived && time.minutes !== sum)) rows.push({ key: time.key, label: time.label, text: formatMinutes(time.minutes) })
  if (summary.value) {
    const since = formatTimeSince(summary.value.lastCookedOn, getTodayDate())
    rows.push({ key: 'cooked', label: roomy.value ? 'Last cooked' : 'cooked', text: roomy.value ? since.replace(/^on /, '') : since })
  }
  return rows
})
</script>

<template>
  <dl v-if="facts.length > 0" class="flex flex-wrap" :class="roomy ? 'gap-x-8.5 gap-y-3' : 'gap-x-1 text-[0.9375rem] text-ink-muted'" data-recipe-facts>
    <div v-for="(fact, at) in facts" :key="fact.key" :data-fact="fact.key" class="min-w-0" :class="roomy ? '' : 'flex gap-1'">
      <span v-if="!roomy && at > 0" aria-hidden="true">·</span>
      <dt :class="roomy ? 'text-sm text-ink-muted' : ''">{{ fact.label }}</dt>
      <dd class="tabular-nums" :class="roomy ? 'mt-0.5 text-lg font-semibold' : ''">{{ fact.text }}</dd>
    </div>
  </dl>
</template>
