<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { MenuListItem } from '@/api'
import MenuDishPicture from './MenuDishPicture.vue'
import { describeMenuFacts, formatMenuWhen, listCardDishes } from './menus'

/** One menu coming up, as a card that is one link. */
const props = defineProps<{ menu: MenuListItem; today: string }>()

const pictured = computed(() => props.menu.dishes.slice(0, 4))
const names = computed(() => listCardDishes(props.menu.dishes.map((dish) => dish.title)))
const facts = computed(() => describeMenuFacts(props.menu.people, props.menu.firstStartAt, props.menu.date))
</script>

<template>
  <RouterLink :to="`/menus/${menu.id}`" class="block h-full rounded-[1.125rem] bg-tint p-2.25 no-underline" data-menu-card>
    <span class="flex h-full flex-col items-center rounded-[0.6875rem] border border-edge px-4 pt-7.5 pb-6.5 text-center sm:px-6">
      <span v-if="pictured.length > 0" class="mb-5 flex justify-center" aria-hidden="true">
        <span v-for="dish in pictured" :key="dish.recipeId" class="-mx-1.25 block overflow-hidden rounded-full border-3 border-tint">
          <MenuDishPicture class="size-16.5! rounded-none!" :recipe-id="dish.recipeId" :title="dish.title" :photo="dish.photo" />
        </span>
      </span>
      <span class="max-w-full font-heading text-[1.75rem] leading-[1.08] font-extrabold tracking-[-0.02em] [overflow-wrap:anywhere] sm:text-[2.125rem]" data-menu-name>{{ menu.name }}</span>
      <span class="mt-1.75 text-base font-semibold text-cook-text" data-menu-when>{{ formatMenuWhen(menu.date, menu.serveTime, today) }}</span>
      <span class="my-4.5 h-px w-11 bg-line-strong" aria-hidden="true" />
      <span v-for="(name, at) in names" :key="at" class="max-w-full text-lg leading-[1.65] [overflow-wrap:anywhere]" data-menu-card-dish>{{ name }}</span>
      <span v-if="names.length === 0" class="text-lg text-ink-muted" data-menu-card-empty>No dishes yet</span>
      <span class="min-h-4.5 flex-1" aria-hidden="true" />
      <span v-if="facts" class="text-[0.9375rem] text-ink-muted" data-menu-facts>{{ facts }}</span>
    </span>
  </RouterLink>
</template>
