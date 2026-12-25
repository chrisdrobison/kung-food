<script setup lang="ts">
import { nextTick, ref } from 'vue'
import { type Delta } from '@/features/recipe/editor/moves'
import { getMoveDelta } from '@/features/recipe/editor/useEditorMoves'
import AppDragHandle from '@/ui/AppDragHandle.vue'
import AppSortable from '@/ui/AppSortable.vue'
import { type SortMove, buildSortAttributes } from '@/ui/sortable'
import { type CookbookLayout, LOOSE } from './cookbookLayout'
import CookbookOrderRows from './CookbookOrderRows.vue'

const props = defineProps<{
  layout: CookbookLayout
  /** Moves a recipe one place, on into the next list at the end of one; false at the edge. */
  step: (id: string, delta: Delta) => boolean
  stepSection: (id: string, delta: Delta) => boolean
  /** Set for a cookbook another household shares, so photos are read through it. */
  cookbookId?: string
}>()
const emit = defineEmits<{ drop: [move: SortMove]; dropSection: [move: SortMove] }>()

const root = ref<HTMLElement | null>(null)

const findDragHandle = (id: string) => root.value?.querySelector<HTMLElement>(`[data-sort-id="${id}"] [data-sort-handle]`)

/** The recipe last moved with the keyboard, which takes the focus where it lands. */
const movedId = ref<string | null>(null)

async function stepRecipe(id: string, delta: Delta) {
  movedId.value = id
  const focused = document.activeElement as HTMLElement | null
  if (props.step(id, delta)) {
    await nextTick()
    findDragHandle(id)?.focus()
  } else focused?.focus()
}

async function handleSectionKeydown(event: KeyboardEvent, id: string) {
  const delta = getMoveDelta(event)
  if (delta === null) return
  event.preventDefault()
  const focused = event.currentTarget as HTMLElement | null
  if (props.stepSection(id, delta)) {
    await nextTick()
    findDragHandle(id)?.focus()
  } else focused?.querySelector<HTMLElement>('[data-sort-handle]')?.focus()
}
</script>

<template>
  <div ref="root" class="sm:max-w-xl" data-order-list>
    <CookbookOrderRows
      v-if="layout.sections.length === 0"
      :list-id="LOOSE"
      :recipes="layout.loose"
      :cookbook-id="cookbookId"
      :keep="movedId"
      @drop="emit('drop', $event)"
      @step="stepRecipe"
    />
    <template v-else>
      <p class="mb-1 font-semibold text-ink-muted" data-order-none>No section</p>
      <CookbookOrderRows :list-id="LOOSE" :recipes="layout.loose" :cookbook-id="cookbookId" :keep="movedId" @drop="emit('drop', $event)" @step="stepRecipe" />
      <AppSortable kind="cookbook-section" list-id="cookbook-sections" class="mt-4 space-y-4" @move="emit('dropSection', $event)">
        <section
          v-for="(section, at) in layout.sections"
          :key="section.id"
          v-bind="buildSortAttributes('cookbook-section', section.id)"
          role="group"
          :aria-label="section.name"
          data-order-section
        >
          <div class="mb-1 flex items-center gap-2" @keydown="handleSectionKeydown($event, section.id)">
            <AppDragHandle
              kind="cookbook-section"
              :aria-label="`Move ${section.name}, position ${at + 1} of ${layout.sections.length}. Press Alt with the up or down arrow to move it.`"
            />
            <h2 class="min-w-0 break-words font-semibold" data-section-name>{{ section.name }}</h2>
          </div>
          <CookbookOrderRows :list-id="section.id" :recipes="section.recipes" :cookbook-id="cookbookId" :keep="movedId" @drop="emit('drop', $event)" @step="stepRecipe" />
        </section>
      </AppSortable>
    </template>
  </div>
</template>
