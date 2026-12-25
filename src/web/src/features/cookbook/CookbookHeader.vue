<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { CookbookColour, CookbookCoverDetail } from '@/api'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import CookbookCover from './CookbookCover.vue'
import { formatRecipeCount, formatSharedWith } from './cookbookSource'

/** The top of a cookbook's page on its tint: the book, the way back, the name, what it holds and what can be done with it. */
const props = defineProps<{
  name: string
  description: string | null
  recipeCount: number
  colour?: CookbookColour
  cover?: CookbookCoverDetail | null
  sharedWith: string[]
  householdId: string | null
  menu: MenuItem[]
  wide: boolean
  /** Set for a cookbook another household shares, so the book's photo is read through it. */
  cookbookId?: string
}>()
defineSlots<{
  /** What the cookbook holds and who has it, in place of the household's own words. */
  line?: () => unknown
  /** The buttons before the menu on a narrow screen's top row. */
  tools?: () => unknown
  /** The buttons before the menu from a wide screen up. */
  actions?: () => unknown
  /** What follows under the words and buttons. */
  default?: () => unknown
  /** What follows the description on a narrow screen. */
  below?: () => unknown
}>()

const who = computed(() => formatSharedWith(props.sharedWith))
</script>

<template>
  <header class="bg-tint px-4 pt-2 pb-5 md:px-6 lg:flex lg:items-center lg:gap-8 lg:px-10 lg:pt-6.5 lg:pb-7.5" data-cookbook-header>
    <div v-if="!wide" class="flex items-center gap-1">
      <RouterLink to="/cookbooks" class="mr-auto -ml-1 inline-flex min-h-(--kf-target) items-center gap-1 text-[0.9375rem] font-semibold text-primary no-underline">
        <AppIcon name="lucide:chevron-left" class="size-5" aria-hidden="true" />Cookbooks
      </RouterLink>
      <slot name="tools" />
      <AppMenu label="More for this cookbook" :items="menu">
        <template #trigger><AppIconButton full icon="lucide:ellipsis" label="More for this cookbook" /></template>
      </AppMenu>
    </div>

    <div class="max-lg:mt-1 max-lg:flex max-lg:items-center max-lg:gap-4 lg:contents">
      <CookbookCover
        class="w-19.5 shrink-0 lg:w-37.5"
        :name="name"
        :colour="colour"
        :cover="cover"
        :household-id="householdId"
        :cookbook-id="cookbookId"
        sizes="(min-width: 64rem) 9.5rem, 5rem"
      />
      <div class="min-w-0 flex-1">
        <RouterLink v-if="wide" to="/cookbooks" class="-ml-1 inline-flex min-h-(--kf-target) items-center gap-1 text-[0.9375rem] font-semibold text-primary no-underline">
          <AppIcon name="lucide:chevron-left" class="size-4.5" aria-hidden="true" />Cookbooks
        </RouterLink>
        <h1 tabindex="-1" class="text-[2rem] leading-[1.12] font-extrabold tracking-[-0.025em] outline-none [overflow-wrap:anywhere] lg:text-[2.875rem]" data-cookbook-name>
          {{ name }}
        </h1>
        <p v-if="description && wide" class="mt-2 text-lg whitespace-pre-line [overflow-wrap:anywhere]" data-cookbook-description>{{ description }}</p>
        <slot name="line">
          <p class="mt-1.5 text-base font-semibold [overflow-wrap:anywhere] lg:mt-2">
            <span data-cookbook-count>{{ formatRecipeCount(recipeCount) }}</span><span v-if="who" class="text-ink-muted" data-cookbook-shared> · {{ who }}</span>
          </p>
        </slot>
        <div v-if="wide" class="mt-4.5 flex flex-wrap items-center gap-2">
          <slot name="actions" />
          <AppMenu label="More for this cookbook" :items="menu">
            <template #trigger><AppIconButton full icon="lucide:ellipsis" label="More for this cookbook" /></template>
          </AppMenu>
        </div>
        <slot />
      </div>
    </div>
    <p v-if="description && !wide" class="mt-3 whitespace-pre-line [overflow-wrap:anywhere]" data-cookbook-description>{{ description }}</p>
    <slot v-if="!wide" name="below" />
  </header>
</template>
