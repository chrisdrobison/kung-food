<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import type { Delta } from '@/features/recipe/editor/moves'
import AppButton from '@/ui/AppButton.vue'
import AppChoiceButtons from '@/ui/AppChoiceButtons.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { LOOSE } from './cookbookLayout'

/** One recipe of the cookbook: its section, its place in it, the cover and taking it out. */
const props = defineProps<{
  /** The recipe the panel is about; kept while the panel closes. */
  recipe: { id: string; title: string } | null
  cookbookName: string
  sections: { id: string; name: string }[]
  /** The section the recipe is in; null for none. */
  sectionId: string | null
  first: boolean
  last: boolean
  isCover?: boolean
  /** Offers to use the recipe as the cover, which only the household that has the cookbook chooses. */
  coverable?: boolean
  /** The words that take the recipe out; the cookbook's name in them when absent. */
  removeWords?: string
  focusAfterClose: () => Pick<HTMLElement, 'focus'> | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ move: [sectionId: string | null]; step: [delta: Delta]; cover: []; remove: [] }>()
defineSlots<{
  /** Rows above the section and order. */
  default?: () => unknown
}>()

const root = ref<HTMLElement | null>(null)

const options = computed(() => [{ label: 'No section', value: LOOSE }, ...props.sections.map((s) => ({ label: s.name, value: s.id }))])

/** A button that reached an end is off, so focus goes to the other one. */
async function moveOnePlace(delta: Delta) {
  emit('step', delta)
  await nextTick()
  const pressed = delta < 0 ? 'earlier' : 'later'
  const other = delta < 0 ? 'later' : 'earlier'
  const button = root.value?.querySelector<HTMLButtonElement>(`[data-recipe-${pressed}]`)
  ;(button?.disabled ? root.value?.querySelector<HTMLElement>(`[data-recipe-${other}]`) : button)?.focus()
}
</script>

<template>
  <AppSidePanel v-model:open="open" beside :title="recipe?.title ?? ''" :focus-after-close="focusAfterClose">
    <div ref="root" class="space-y-5" data-recipe-panel>
      <slot />
      <div v-if="sections.length > 0">
        <h3 class="pb-2 font-sans text-sm font-semibold">Section</h3>
        <AppChoiceButtons
          rows
          label="Section"
          :options="options"
          :model-value="sectionId ?? LOOSE"
          data-recipe-sections
          @update:model-value="emit('move', $event === LOOSE ? null : ($event ?? null))"
        />
      </div>
      <div>
        <h3 class="pb-2 font-sans text-sm font-semibold">Order</h3>
        <div class="grid grid-cols-2 gap-2">
          <AppButton variant="secondary" label="Earlier" icon="lucide:arrow-up" :disabled="first" data-recipe-earlier @click="moveOnePlace(-1)" />
          <AppButton variant="secondary" label="Later" icon="lucide:arrow-down" :disabled="last" data-recipe-later @click="moveOnePlace(1)" />
        </div>
      </div>
      <!-- Not `disabled`, which would drop focus from the button the moment it becomes the cover. -->
      <AppButton
        v-if="coverable"
        variant="secondary"
        :label="isCover ? 'On the cover' : 'Use as the cover'"
        :aria-disabled="isCover || undefined"
        data-recipe-cover-use
        @click="!isCover && emit('cover')"
      />
      <div class="border-t border-line pt-2">
        <AppButton variant="quiet" icon="lucide:x" class="-ml-3 text-tone-bad-ink" data-recipe-remove @click="emit('remove')">
          <span class="text-left [overflow-wrap:anywhere]">{{ removeWords ?? `Take it out of ${cookbookName}` }}</span>
        </AppButton>
      </div>
    </div>
    <template #foot>
      <AppButton class="flex-1" label="Done" data-recipe-done @click="open = false" />
    </template>
  </AppSidePanel>
</template>
