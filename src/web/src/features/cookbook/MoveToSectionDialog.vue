<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppRadioGroup from '@/ui/AppRadioGroup.vue'
import { LOOSE } from './cookbookLayout'

const props = defineProps<{
  /** The recipe to move; the dialog is open while there is one. */
  recipe: { id: string; title: string } | null
  sections: { id: string; name: string }[]
  /** The section the recipe is in now; null for none. */
  current: string | null
  /** The element to focus once a move is made; the recipe's card has moved, so what opened the dialog is gone. */
  focusAfter?: (recipeId: string) => HTMLElement | null | undefined
}>()
const emit = defineEmits<{ move: [recipeId: string, sectionId: string | null]; close: [] }>()

const choice = ref(LOOSE)
const shown = ref(props.recipe)
let movedId: string | null = null
watch(
  () => props.recipe,
  (recipe) => {
    if (recipe) {
      shown.value = recipe
      movedId = null
    }
    choice.value = props.current ?? LOOSE
  },
)

const options = computed(() => [{ label: 'No section', value: LOOSE }, ...props.sections.map((s) => ({ label: s.name, value: s.id }))])

function move() {
  movedId = null
  if (props.recipe && choice.value !== (props.current ?? LOOSE)) {
    movedId = props.recipe.id
    emit('move', props.recipe.id, choice.value === LOOSE ? null : choice.value)
  }
  emit('close')
}
</script>

<template>
  <AppDialog
    :open="recipe !== null"
    :title="shown ? `Move “${shown.title}”` : ''"
    :focus-after-close="() => (movedId ? focusAfter?.(movedId) : undefined)"
    @update:open="!$event && emit('close')"
  >
    <AppRadioGroup v-model="choice" label="Section" :options="options" data-move-choice />
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="emit('close')" />
      <AppButton label="Move" data-move-confirm @click="move" />
    </template>
  </AppDialog>
</template>
