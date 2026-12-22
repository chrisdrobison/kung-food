<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { MenuDetail } from '@/api'
import AppInfo from '@/ui/AppInfo.vue'
import { groupTimelineByDay, listUntimedDishes } from './menus'

const props = defineProps<{ menu: MenuDetail }>()

const days = computed(() => groupTimelineByDay(props.menu.timeline, props.menu.date))
const untimed = computed(() => listUntimedDishes(props.menu))
</script>

<template>
  <section aria-labelledby="menu-timeline-title" data-menu-timeline>
    <div class="flex items-center gap-1">
      <h2 id="menu-timeline-title" class="text-lg font-semibold">Timeline</h2>
      <AppInfo label="About the timeline">
        <p>When to start each dish so that everything is ready at serving time. The times come from the recipes and do not grow when you make more, so allow extra for a big batch.</p>
      </AppInfo>
    </div>
    <div v-for="day in days" :key="day.heading ?? 'day'" class="mt-2" data-menu-timeline-day>
      <h3 v-if="day.heading" class="font-medium text-ink-muted" data-menu-timeline-heading>{{ day.heading }}</h3>
      <ol class="mt-1 space-y-1">
        <li v-for="row in day.rows" :key="row.key" class="grid grid-cols-[3.5rem_8rem_minmax(0,1fr)] gap-x-2" data-menu-timeline-row :data-kind="row.label">
          <span class="font-mono tabular-nums">{{ row.time }}</span>
          <span :class="row.label === 'Serve' ? 'font-semibold' : ''">{{ row.label }}</span>
          <span class="min-w-0 [overflow-wrap:anywhere]">{{ row.title }}</span>
        </li>
      </ol>
    </div>
    <p v-if="untimed.length > 0" class="mt-3 text-sm text-ink-muted" data-menu-untimed>
      No times:
      <template v-for="(dish, at) in untimed" :key="dish.id"
        ><RouterLink :to="`/recipes/${dish.recipeId}/edit`" class="underline">{{ dish.title }}</RouterLink
        ><template v-if="at < untimed.length - 1">, </template></template
      >
    </p>
  </section>
</template>
