<script setup lang="ts">
import { nextTick } from 'vue'
import type { RecipeListItem } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { moveDelta } from '@/features/recipe/editor/useEditorMoves'
import RecipeThumbnail from '@/features/recipe/photo/RecipeThumbnail.vue'
import AppDragHandle from '@/ui/AppDragHandle.vue'
import AppSortable from '@/ui/AppSortable.vue'
import { type SortMove, sortItem } from '@/ui/sortable'
import type { Delta } from './cookbookOrder'

const props = defineProps<{
  recipes: RecipeListItem[]
  /** Moves a recipe one place; false at the edge. */
  step: (id: string, delta: Delta) => boolean
  /** Set for a cookbook another household shares, so photos are read through it. */
  cookbookId?: string
}>()
const emit = defineEmits<{ drop: [id: string, index: number] }>()

const household = useHouseholdStore()

function keydown(event: KeyboardEvent, id: string) {
  const delta = moveDelta(event)
  if (delta === null) return
  event.preventDefault()
  const handle = event.currentTarget as HTMLElement | null
  const list = handle?.closest('ul')
  if (props.step(id, delta)) void nextTick(() => list?.querySelector<HTMLElement>(`[data-sort-id="${id}"] [data-sort-handle]`)?.focus())
  else handle?.focus()
}

const dropped = (move: SortMove) => emit('drop', move.id, move.index)
</script>

<template>
  <AppSortable tag="ul" kind="cookbook-recipe" list-id="cookbook-recipes" class="divide-y divide-line sm:max-w-xl" data-recipe-list @move="dropped">
    <li
      v-for="(recipe, at) in recipes"
      :key="recipe.id"
      v-bind="sortItem('cookbook-recipe', recipe.id)"
      class="flex items-center gap-2 py-2"
      data-cookbook-recipe
    >
      <AppDragHandle
        kind="cookbook-recipe"
        :aria-label="`Move ${recipe.title}, position ${at + 1} of ${recipes.length}. Press Alt with the up or down arrow to move it.`"
        @keydown="keydown($event, recipe.id)"
      />
      <RecipeThumbnail class="size-10!" :household-id="household.householdId" :recipe-id="recipe.id" :photo="recipe.photo" :cookbook-id="cookbookId" />
      <span class="min-w-0 flex-1 break-words font-semibold" data-recipe-title>{{ recipe.title }}</span>
    </li>
  </AppSortable>
</template>
