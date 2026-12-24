<script setup lang="ts">
import { computed } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import AiMark from './AiMark.vue'
import { formatAiMark } from './aiReview'
import FactsEditor from './FactsEditor.vue'
import type { RecipeEditor } from './recipeEditor'
import TagsEditor from './TagsEditor.vue'

const props = defineProps<{
  editor: RecipeEditor
  errors: Record<string, string>
  tagged: boolean
  tinted: boolean
  /** Offers the other ways to start a new recipe. */
  bringable: boolean
}>()

const titleSize = computed(() => (props.editor.draft.title.length > 40 ? 'text-[1.75rem]/[1.1] md:text-[1.75rem]/[1.1] lg:text-[2.25rem]/[1.1] xl:text-[2.75rem]/[1.08]' : ['text-[2.125rem]/[1.08] md:text-[2.125rem]/[1.08] lg:text-[2.75rem]/[1.06]', props.tinted ? 'xl:text-[3.5rem]/[1.04]' : 'xl:text-[3rem]/[1.04]'].join(' ')))

const setTitle = (text: string) => props.editor.set(props.editor.draft, 'title', text.replace(/\s*[\r\n]+\s*/g, ' '))

const ways = [
  { label: 'Link', icon: 'lucide:link', to: '/recipes/import' },
  { label: 'Photo', icon: 'lucide:image', to: '/recipes/import?source=file' },
  { label: 'Paste', icon: 'lucide:clipboard-paste', to: '/recipes/import?source=text' },
] as const
</script>

<template>
  <div class="grid" :class="$slots.picture ? 'lg:grid-cols-2' : ''">
    <div v-if="$slots.picture" class="flex flex-col lg:order-2"><slot name="picture" /></div>
    <div
      class="space-y-5 px-4 pb-4 md:px-6 lg:order-1 lg:flex lg:flex-col lg:justify-center lg:pb-8.5"
      :class="tinted ? 'pt-3 lg:bg-tint lg:px-4 lg:pt-8.5 xl:pr-8 xl:pl-10' : 'pt-5 xl:px-10'"
    >
      <slot name="above" />
      <div @focusout="editor.leave(editor.draft, 'title')">
        <AppTextarea
          label="Title"
          hide-label
          autoresize
          :rows="1"
          name="title"
          placeholder="Name this recipe"
          :title-class="titleSize"
          :model-value="editor.draft.title"
          :error="errors.title"
          @update:model-value="setTitle"
          @keydown.enter.prevent
        />
        <AiMark v-if="editor.ai?.title" class="mt-1" part="title" :text="formatAiMark(editor.ai)" />
      </div>
      <FactsEditor :editor="editor" :errors="errors" />
      <TagsEditor v-if="tagged" :editor="editor" :errors="errors" />
      <div v-if="bringable" class="flex flex-wrap items-center gap-2 text-sm pointer-coarse:gap-3" data-bring-in>
        <span class="text-ink-muted">Or bring one in</span>
        <AppButton v-for="way in ways" :key="way.label" class="pointer-coarse:min-h-11" variant="secondary" small :icon="way.icon" :label="way.label" :to="way.to" />
      </div>
    </div>
  </div>
</template>
