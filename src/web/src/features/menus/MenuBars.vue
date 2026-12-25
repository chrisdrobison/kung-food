<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { MenuDetail } from '@/api'
import AppIconButton from '@/ui/AppIconButton.vue'
import { useContainerWidth } from '@/ui/useContainerWidth'
import { buildMenuAxis, buildMenuBars, findPlaceOnAxis } from './menuBars'
import MenuDishPicture from './MenuDishPicture.vue'
import MenuLegendInfo from './MenuLegendInfo.vue'
import { buildDishAddress, describeDishMakes } from './menus'
import { isOnTheDay } from './menuTimes'

/** A row for each dish with a bar that ends at the serving line. */
const props = defineProps<{ menu: MenuDetail; now: string; online: boolean; openDishId: string | null }>()
const emit = defineEmits<{ change: [dishId: string] }>()

/** The width assumed until the track has one. */
const usualWidth = 600
const track = ref<HTMLElement | null>(null)
const width = useContainerWidth(track)

const axis = computed(() => buildMenuAxis(props.menu, width.value || usualWidth))
const bars = computed(() => new Map(buildMenuBars(props.menu).map((bar) => [bar.dishId, bar])))
const nowAt = computed(() => (axis.value && isOnTheDay(props.menu.timeline, props.now) ? findPlaceOnAxis(axis.value, props.now) : null))

const toPercent = (fraction: number) => `${fraction * 100}%`
const columns = 'grid grid-cols-[clamp(11rem,30%,17rem)_minmax(0,1fr)_3.5rem] gap-x-4'
</script>

<template>
  <div data-menu-bars>
    <div :class="columns" class="items-end pb-2" aria-hidden="true">
      <span />
      <div ref="track" class="relative h-6 text-sm text-ink-muted" data-menu-axis>
        <template v-if="axis">
          <span v-for="tick in axis.ticks" :key="tick.at" class="absolute -translate-x-1/2 whitespace-nowrap" :style="{ left: toPercent(tick.at) }" data-menu-tick>{{ tick.label }}</span>
          <span class="absolute right-0 translate-x-1/2 text-[0.9375rem] font-bold whitespace-nowrap text-cook-text" data-menu-serve-label>{{ axis.serveLabel }}</span>
        </template>
      </div>
      <span />
    </div>

    <ul class="border-b border-line">
      <li
        v-for="dish in menu.dishes"
        :key="dish.id"
        :class="[columns, 'min-h-20.5 items-center border-t border-line', openDishId === dish.id && 'bg-accent-soft']"
        data-menu-dish
        :data-dish-id="dish.id"
      >
        <div class="flex min-w-0 items-center gap-3 py-3">
          <MenuDishPicture class="size-14! rounded-xl!" :recipe-id="dish.recipeId" :title="dish.title" :photo="dish.photo" />
          <div class="min-w-0 leading-tight">
            <RouterLink v-if="!dish.recipeGone" :to="buildDishAddress(dish)" class="kf-hit block font-heading text-lg leading-[1.15] font-bold no-underline [overflow-wrap:anywhere]" data-menu-dish-title
              >{{ dish.title }}</RouterLink
            >
            <span v-else class="block font-heading text-lg leading-[1.15] font-bold text-ink-muted [overflow-wrap:anywhere]" data-menu-dish-title>{{ dish.title }}</span>
            <span class="mt-0.5 block text-sm text-ink-muted" data-menu-dish-makes>{{ dish.recipeGone ? 'Recipe gone' : describeDishMakes(dish) }}</span>
          </div>
        </div>

        <div class="relative flex min-w-0 flex-col justify-center self-stretch">
          <template v-if="axis">
            <span v-for="tick in axis.ticks" :key="tick.at" class="absolute inset-y-0 w-px bg-line" :style="{ left: toPercent(tick.at) }" aria-hidden="true" />
            <span class="absolute inset-y-0 -right-px w-0.75 bg-cook" aria-hidden="true" />
            <span v-if="nowAt !== null" class="absolute inset-y-0 -ml-px w-0.75 bg-ink" :style="{ left: toPercent(nowAt) }" aria-hidden="true" data-menu-now />
          </template>
          <template v-if="bars.get(dish.id)">
            <div class="relative mt-3 h-8" aria-hidden="true">
              <span class="absolute inset-y-0 right-0 flex min-w-1.5 justify-end overflow-hidden rounded-lg bg-prep" :style="{ width: toPercent(1 - bars.get(dish.id)!.from) }" data-menu-bar>
                <span class="h-full bg-primary" :style="{ width: toPercent(bars.get(dish.id)!.cooking) }" data-menu-bar-cooking />
              </span>
            </div>
            <p class="relative mt-1 pr-2 pb-2 text-right text-[0.9375rem] leading-snug font-semibold">
              <span class="box-decoration-clone px-1" :class="openDishId === dish.id ? 'bg-accent-soft' : 'bg-ground'" data-menu-bar-words>{{ bars.get(dish.id)!.words }}</span>
            </p>
          </template>
          <p v-else-if="!dish.recipeGone" class="relative self-start pr-2 text-[0.9375rem] text-ink-muted" data-menu-no-times>
            <span class="py-2 pr-2" :class="openDishId === dish.id ? 'bg-accent-soft' : 'bg-ground'"
              >No times yet. <RouterLink :to="`/recipes/${dish.recipeId}/edit`" class="kf-hit inline-block font-semibold text-ink underline">Add them</RouterLink></span
            >
          </p>
        </div>

        <AppIconButton full icon="lucide:ellipsis" :label="`Change ${dish.title}`" :disabled="!online" :data-menu-dish-change="dish.id" @click="emit('change', dish.id)" />
      </li>
    </ul>

    <div class="mt-3 flex flex-wrap items-center gap-x-5 gap-y-1 text-[0.9375rem] text-ink-muted">
      <span class="flex items-center gap-2"><span class="h-3.5 w-5.5 rounded bg-prep" aria-hidden="true" />Getting it ready</span>
      <span class="flex items-center gap-2"><span class="h-3.5 w-5.5 rounded bg-primary" aria-hidden="true" />Cooking</span>
      <MenuLegendInfo />
    </div>
  </div>
</template>
