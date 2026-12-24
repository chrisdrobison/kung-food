<script setup lang="ts">
import { computed } from 'vue'
import AppField from '@/ui/AppField.vue'
import { formatMinutes } from '../servings'
import { formatMakes, readMakes, readTime } from './factText'
import type { RecipeEditor } from './recipeEditor'

const props = defineProps<{ editor: RecipeEditor; errors: Record<string, string> }>()

type Fact = 'makes' | 'prepMinutes' | 'cookMinutes' | 'totalMinutes'

const readMinutes = (text: string) => {
  const reading = readTime(text)
  return reading.ok ? (reading.minutes ?? undefined) : undefined
}

const total = computed(() => {
  const prep = readMinutes(props.editor.draft.prepMinutes)
  const cook = readMinutes(props.editor.draft.cookMinutes)
  return prep !== undefined && cook !== undefined ? formatMinutes(prep + cook) : 'Adds up'
})

const facts = computed(() => [
  { key: 'makes' as Fact, name: 'yield', label: 'Makes', placeholder: '4 servings', width: 'sm:w-28' },
  { key: 'prepMinutes' as Fact, name: 'prepMinutes', label: 'Prep', placeholder: '10 min', width: 'sm:w-20' },
  { key: 'cookMinutes' as Fact, name: 'cookMinutes', label: 'Cook', placeholder: '30 min', width: 'sm:w-20' },
  { key: 'totalMinutes' as Fact, name: 'totalMinutes', label: 'Total', placeholder: total.value, width: 'sm:w-21' },
])

/** The text as the recipe page would show it, or as it is when it cannot be read. */
function rewriteText(key: Fact, text: string) {
  if (key === 'makes') {
    if (text === props.editor.draft.storedMakes?.text) return text
    const reading = readMakes(text)
    return reading.ok ? formatMakes(reading.value) : text
  }
  const minutes = readMinutes(text)
  return minutes === undefined ? text : formatMinutes(minutes)
}

function leave(key: Fact) {
  const text = props.editor.draft[key]
  const written = rewriteText(key, text)
  if (written !== text) props.editor.set(props.editor.draft, key, written)
  props.editor.leave(props.editor.draft, key)
}
</script>

<template>
  <div class="grid grid-cols-2 gap-x-5.5 gap-y-3 sm:flex sm:flex-wrap" data-facts-editor>
    <div v-for="fact in facts" :key="fact.key" :class="fact.width" @focusout="leave(fact.key)">
      <AppField
        :label="fact.label"
        underline
        :placeholder="fact.placeholder"
        :name="fact.name"
        autocomplete="off"
        :model-value="editor.draft[fact.key]"
        :error="errors[fact.name]"
        @update:model-value="editor.set(editor.draft, fact.key, $event)"
      />
    </div>
  </div>
</template>
