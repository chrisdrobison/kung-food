<script setup lang="ts">
import { computed } from 'vue'
import type { NutritionDetail } from '@/api'
import AppInfo from '@/ui/AppInfo.vue'
import { buildNutrientRows, formatNutritionBasis } from './nutrition'

const props = defineProps<{ nutrition: NutritionDetail; notCounted: string[] }>()

const rows = computed(() => buildNutrientRows(props.nutrition))
const anyPartial = computed(() => rows.value.some((row) => row.partial))
</script>

<template>
  <div data-nutrition>
    <div class="mb-3 flex items-center gap-1">
      <p class="min-w-0" data-nutrition-basis>{{ formatNutritionBasis(nutrition) }}</p>
      <AppInfo label="About this nutrition">
        <p>An estimate, worked out from the weight of each ingredient and average figures for that food from the USDA, a US government food database.</p>
        <template v-if="notCounted.length > 0">
          <p>Not counted, because Kung Food has no nutrition figures or weight for it, or it links to another recipe:</p>
          <ul class="list-disc space-y-1 pl-5" data-nutrition-not-counted>
            <li v-for="(text, at) in notCounted" :key="at">{{ text }}</li>
          </ul>
        </template>
        <p v-if="anyPartial" data-nutrition-partial-note>≥ means at least this much: some ingredients have no figure for it.</p>
      </AppInfo>
    </div>
    <dl class="max-w-xs divide-y divide-line" data-nutrition-list>
      <div v-for="row in rows" :key="row.key" class="flex justify-between gap-4 py-1.5" :class="row.indent ? 'pl-4 text-ink-muted' : ''" :data-nutrient="row.key">
        <dt>{{ row.name }}</dt>
        <dd class="tabular-nums">
          <template v-if="row.words"
            ><span aria-hidden="true">{{ row.text }}</span
            ><span class="sr-only">{{ row.words }}</span></template
          >
          <template v-else>{{ row.text }}</template>
        </dd>
      </div>
    </dl>
  </div>
</template>
