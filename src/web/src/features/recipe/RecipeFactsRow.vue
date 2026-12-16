<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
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
  <nav v-if="recipe.tags.length > 0" aria-label="Tags" class="mt-3" data-recipe-tags>
    <ul class="flex flex-wrap gap-2">
      <li v-for="tag in recipe.tags" :key="tag">
        <RouterLink
          :to="{ path: '/recipes', query: { tag } }"
          data-recipe-tag
          class="inline-flex min-h-(--kf-target) items-center rounded-full bg-sunken px-3 text-ink ring-1 ring-line"
          >{{ tag }}</RouterLink
        >
      </li>
    </ul>
  </nav>
</template>
