<script setup lang="ts">
import type { RecipeListItem } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { type Delta } from '@/features/recipe/editor/moves'
import { getMoveDelta } from '@/features/recipe/editor/useEditorMoves'
import RecipeThumbnail from '@/features/recipe/photo/RecipeThumbnail.vue'
import AppDragHandle from '@/ui/AppDragHandle.vue'
import AppSortable from '@/ui/AppSortable.vue'
import { type SortMove, buildSortAttributes } from '@/ui/sortable'

defineProps<{
  listId: string
  recipes: RecipeListItem[]
  /** Set for a cookbook another household shares, so photos are read through it. */
  cookbookId?: string
}>()
const emit = defineEmits<{ drop: [move: SortMove]; step: [id: string, delta: Delta] }>()

const household = useHouseholdStore()

function onKeydown(event: KeyboardEvent, id: string) {
  const delta = getMoveDelta(event)
  if (delta === null) return
  event.preventDefault()
  emit('step', id, delta)
}
</script>

<template>
  <AppSortable
    tag="ul"
    kind="cookbook-recipe"
    :list-id="listId"
    :class="['divide-y divide-line', recipes.length === 0 && 'min-h-10 rounded-lg border border-dashed border-line']"
    data-recipe-list
    @move="emit('drop', $event)"
  >
    <li
      v-for="(recipe, at) in recipes"
      :key="recipe.id"
      v-bind="buildSortAttributes('cookbook-recipe', recipe.id)"
      class="flex items-center gap-2 py-2"
      data-cookbook-recipe
    >
      <AppDragHandle
        kind="cookbook-recipe"
        :aria-label="`Move ${recipe.title}, position ${at + 1} of ${recipes.length}. Press Alt with the up or down arrow to move it.`"
        @keydown="onKeydown($event, recipe.id)"
      />
      <RecipeThumbnail class="size-10!" :household-id="household.householdId" :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" :cookbook-id="cookbookId" />
      <span class="min-w-0 flex-1 break-words font-semibold" data-recipe-title>{{ recipe.title }}</span>
    </li>
  </AppSortable>
</template>
