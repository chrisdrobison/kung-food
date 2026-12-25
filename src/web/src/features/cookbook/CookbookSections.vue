<script setup lang="ts">
import { computed } from 'vue'
import type { RecipeListItem } from '@/api'
import AppLongRows from '@/ui/AppLongRows.vue'
import { shareDrawnFirst } from '@/ui/drawnFirst'
import type { CookbookLayout, CookbookSection } from './cookbookLayout'

const props = defineProps<{
  layout: CookbookLayout
  /** Leaves out the sections that hold no recipe, as a household that only reads the cookbook sees it. */
  hideEmpty?: boolean
  /** The recipe a panel is open on, whose card is always drawn. */
  keep?: string | null
  /** Names the cookbook, so going back to it finds the same place. */
  remember?: string
}>()

defineSlots<{
  /** One `li` for the recipe. */
  recipe: (props: { recipe: RecipeListItem }) => unknown
  /** The section's heading, when the name is not just shown. */
  heading?: (props: { section: CookbookSection }) => unknown
  /** What a section's heading is followed by, such as its menu. */
  'section-menu'?: (props: { section: CookbookSection }) => unknown
}>()

/** Rows with lines between them on a phone, a grid of cards from there up. */
const grid =
  'grid grid-cols-1 max-sm:divide-y max-sm:divide-line max-sm:border-y max-sm:border-line max-sm:[&>li]:py-2.5 sm:grid-cols-[repeat(auto-fill,minmax(13rem,1fr))] sm:gap-x-5.5 sm:gap-y-7'

const shownSections = computed(() => props.layout.sections.filter((section) => !props.hideEmpty || section.recipes.length > 0))
const drawnFirst = computed(() => shareDrawnFirst([props.layout.loose, ...shownSections.value.map((section) => section.recipes)].map((recipes) => recipes.length)))
const shared = computed(() => ({
  label: (recipe: RecipeListItem) => recipe.title,
  attributes: (recipe: RecipeListItem) => ({ 'data-recipe-id': recipe.id, class: 'scroll-my-4' }),
  keep: props.keep,
  remember: props.remember,
}))
</script>

<template>
  <div class="flex flex-col gap-8.5">
    <ul v-if="layout.loose.length > 0 || layout.sections.length === 0" :class="grid" data-recipe-list>
      <AppLongRows v-slot="{ item }" :items="layout.loose" v-bind="shared"><slot name="recipe" :recipe="item" /></AppLongRows>
    </ul>
    <section v-for="(section, at) in shownSections" :key="section.id" :aria-labelledby="`section-${section.id}`" data-cookbook-section>
      <div class="mb-2 flex items-center justify-between gap-3">
        <slot name="heading" :section="section">
          <h2 :id="`section-${section.id}`" tabindex="-1" class="min-w-0 flex-1 text-[1.375rem] font-bold outline-none [overflow-wrap:anywhere] sm:text-[1.625rem]" :data-section-id="section.id" data-section-heading>
            {{ section.name }}
          </h2>
        </slot>
        <slot name="section-menu" :section="section" />
      </div>
      <ul v-if="section.recipes.length > 0" :class="grid" data-recipe-list>
        <AppLongRows v-slot="{ item }" :items="section.recipes" :first="drawnFirst[at + 1]" v-bind="shared"><slot name="recipe" :recipe="item" /></AppLongRows>
      </ul>
      <p v-else class="text-ink-muted" data-section-empty>No recipes yet.</p>
    </section>
  </div>
</template>
