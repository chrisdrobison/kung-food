<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { MenuDetail, MenuDishDetail } from '@/api'
import AppIconButton from '@/ui/AppIconButton.vue'
import MenuDishPicture from './MenuDishPicture.vue'
import MenuLegendInfo from './MenuLegendInfo.vue'
import { buildDishAddress, describeDishMakes, groupTimelineByDay, listUnplacedDishes, type TimelineRow } from './menus'
import { findNextStep, formatClockTime, isOnTheDay } from './menuTimes'

/** The menu on a narrow screen: what to do in time order, then the dishes the timeline leaves out. */
const props = defineProps<{ menu: MenuDetail; now: string; online: boolean }>()
const emit = defineEmits<{ change: [dishId: string] }>()

const days = computed(() => groupTimelineByDay(props.menu.timeline, props.menu.date))
const unplaced = computed(() => listUnplacedDishes(props.menu))
const dishes = computed(() => new Map(props.menu.dishes.map((dish) => [dish.id, dish])))
const onTheDay = computed(() => isOnTheDay(props.menu.timeline, props.now))
const nextAt = computed(() => findNextStep(props.menu.timeline, props.now)?.at)

const isNext = (row: TimelineRow) => onTheDay.value && row.at === nextAt.value
const isPassed = (row: TimelineRow) => onTheDay.value && row.at < props.now

const describeRow = (row: TimelineRow) => (row.kind === 'Start' ? 'Start' : 'Start cooking')
const describeFirstRow = (row: TimelineRow, dish: MenuDishDetail) => {
  const makes = describeDishMakes(dish)
  return `${describeRow(row)} · ${makes.charAt(0).toLowerCase()}${makes.slice(1)}`
}
const columns = 'grid min-h-17 grid-cols-[4.5rem_minmax(0,1fr)] items-center gap-x-3 py-2.5'
</script>

<template>
  <div data-menu-schedule>
    <div v-for="day in days" :key="day.heading ?? 'day'" data-menu-day>
      <h2 v-if="day.heading" class="pt-3 pb-1 text-base font-semibold text-ink-muted" data-menu-day-heading>{{ day.heading }}</h2>
      <ol>
        <li
          v-for="row in day.rows"
          :key="row.key"
          :class="[columns, row.kind === 'Serve' ? 'border-t-2 border-cook text-cook-text' : 'border-t border-line', isNext(row) && '-mx-2 rounded-xl bg-tone-caution px-2', isPassed(row) && 'text-ink-muted']"
          data-menu-step
          :data-next="isNext(row) || undefined"
          :data-passed="isPassed(row) || undefined"
        >
          <span class="text-[0.9375rem] font-semibold whitespace-nowrap tabular-nums" data-menu-step-time>{{ formatClockTime(row.at) }}</span>
          <span v-if="row.kind === 'Serve'" class="font-heading text-xl font-bold" data-menu-step-words>Serve</span>
          <div v-else-if="row.first && dishes.get(row.dishId!)" class="flex min-w-0 items-center gap-3">
            <MenuDishPicture class="size-13! rounded-xl!" :recipe-id="dishes.get(row.dishId!)!.recipeId" :title="row.title!" :photo="dishes.get(row.dishId!)!.photo" />
            <span class="min-w-0 flex-1 leading-tight">
              <RouterLink :to="buildDishAddress(dishes.get(row.dishId!)!)" class="kf-hit block font-heading text-lg leading-[1.15] font-bold no-underline [overflow-wrap:anywhere]" data-menu-dish-title
                >{{ row.title }}</RouterLink
              >
              <span class="block text-sm" data-menu-step-words>{{ describeFirstRow(row, dishes.get(row.dishId!)!) }}</span>
            </span>
            <AppIconButton full icon="lucide:ellipsis" :label="`Change ${row.title}`" :disabled="!online" :data-menu-dish-change="row.dishId" @click="emit('change', row.dishId!)" />
          </div>
          <span v-else class="min-w-0 [overflow-wrap:anywhere]" data-menu-step-words>{{ describeRow(row) }} {{ row.title }}</span>
        </li>
      </ol>
    </div>

    <ul v-if="unplaced.length > 0">
      <li v-for="dish in unplaced" :key="dish.id" class="flex min-h-17 items-center gap-3 border-t border-line py-2.5" data-menu-unplaced>
        <MenuDishPicture class="size-13! rounded-xl!" :recipe-id="dish.recipeId" :title="dish.title" :photo="dish.photo" />
        <span class="min-w-0 flex-1 leading-tight">
          <RouterLink v-if="!dish.recipeGone" :to="buildDishAddress(dish)" class="kf-hit block font-heading text-lg leading-[1.15] font-bold no-underline [overflow-wrap:anywhere]" data-menu-dish-title
            >{{ dish.title }}</RouterLink
          >
          <span v-else class="block font-heading text-lg leading-[1.15] font-bold text-ink-muted [overflow-wrap:anywhere]" data-menu-dish-title>{{ dish.title }}</span>
          <span v-if="dish.recipeGone" class="block text-sm text-ink-muted">Recipe gone</span>
          <span v-else class="block text-sm text-ink-muted"
            >No times yet. <RouterLink :to="`/recipes/${dish.recipeId}/edit`" class="kf-hit inline-block font-semibold text-ink underline">Add them</RouterLink></span
          >
        </span>
        <AppIconButton full icon="lucide:ellipsis" :label="`Change ${dish.title}`" :disabled="!online" :data-menu-dish-change="dish.id" @click="emit('change', dish.id)" />
      </li>
    </ul>
    <MenuLegendInfo class="mt-2" />
  </div>
</template>
