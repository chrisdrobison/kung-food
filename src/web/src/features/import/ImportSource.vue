<script setup lang="ts">
import { ref } from 'vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'

/** Holds the source of a draft: a column beside the recipe on a wide screen, else a panel opened on request. */
const props = defineProps<{ name: string; column: boolean }>()
defineEmits<{ close: [] }>()
const sheet = defineModel<boolean>('sheet', { required: true })
const heading = ref<HTMLElement | null>(null)
/** A sheet that closes because the column took its place hands focus to the column. */
const findHeadingAfterClose = () => (props.column ? heading.value : null)
</script>

<template>
  <section
    v-if="column"
    aria-labelledby="import-source"
    class="sticky top-(--kf-editor-bar) flex max-h-[calc(100dvh-var(--kf-editor-bar))] flex-col [--kf-editor-bar:calc(var(--kf-control)+1rem+1px)]"
    data-source-panel
  >
    <header class="flex items-center justify-between gap-2 pt-3.5 pr-3 pb-2.5 pl-5">
      <h2 id="import-source" ref="heading" tabindex="-1" class="text-[1.375rem] leading-[1.12] font-bold outline-none" data-source-heading>{{ name }}</h2>
      <AppIconButton full icon="lucide:x" label="Close" @click="$emit('close')" />
    </header>
    <div class="min-h-0 flex-1 overflow-y-auto px-6 pt-3 pb-6"><slot /></div>
  </section>
  <AppSidePanel v-model:open="sheet" :title="name" :focus-after-close="findHeadingAfterClose">
    <div data-source-panel><slot /></div>
  </AppSidePanel>
</template>
