<script setup lang="ts">
import type { RecipeListItem } from '@/api'
import type { CookbookLayout, CookbookSection } from './cookbookLayout'

const props = defineProps<{
  layout: CookbookLayout
  /** Leaves out the sections that hold no recipe, as a household that only reads the cookbook sees it. */
  hideEmpty?: boolean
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

const getShownSections = () => props.layout.sections.filter((section) => !props.hideEmpty || section.recipes.length > 0)
</script>

<template>
  <div class="flex flex-col gap-8.5">
    <ul v-if="layout.loose.length > 0 || layout.sections.length === 0" :class="grid" data-recipe-list>
      <template v-for="recipe in layout.loose" :key="recipe.id"><slot name="recipe" :recipe="recipe" /></template>
    </ul>
    <section v-for="section in getShownSections()" :key="section.id" :aria-labelledby="`section-${section.id}`" data-cookbook-section>
      <div class="mb-2 flex items-center justify-between gap-3">
        <slot name="heading" :section="section">
          <h2 :id="`section-${section.id}`" tabindex="-1" class="min-w-0 flex-1 text-[1.375rem] font-bold outline-none [overflow-wrap:anywhere] sm:text-[1.625rem]" :data-section-id="section.id" data-section-heading>
            {{ section.name }}
          </h2>
        </slot>
        <slot name="section-menu" :section="section" />
      </div>
      <ul v-if="section.recipes.length > 0" :class="grid" data-recipe-list>
        <template v-for="recipe in section.recipes" :key="recipe.id"><slot name="recipe" :recipe="recipe" /></template>
      </ul>
      <p v-else class="text-ink-muted" data-section-empty>No recipes yet.</p>
    </section>
  </div>
</template>
