<script setup lang="ts">
import { computed } from 'vue'
import type { RouteLocationRaw } from 'vue-router'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'
import { formatPlural } from './useEditorMoves'

const props = defineProps<{ title: string; hint?: string; changes: number; back: RouteLocationRaw; working: boolean }>()
defineEmits<{ undo: [] }>()

const wide = useMediaQuery('(min-width: 40rem)')
const counted = computed(() => (props.changes > 0 ? formatPlural(props.changes, 'change') : ''))
</script>

<template>
  <div class="sticky top-0 z-10 flex items-center gap-2 border-b border-line bg-ground px-3 py-2 sm:gap-3 md:px-6 xl:px-10" data-editor-bar>
    <AppIconButton v-if="!wide" full icon="lucide:x" label="Cancel" :to="back" />
    <h1 data-page-heading tabindex="-1" class="min-w-0 text-base font-bold break-words outline-none sm:text-xl" :class="!wide && counted ? 'sr-only' : ''">{{ title }}</h1>
    <p class="min-w-0 flex-1 text-[0.9375rem] text-ink-muted sm:pl-3">
      <span v-if="counted" data-editor-changes>{{ counted }}</span>
      <span v-else-if="wide && hint">{{ hint }}</span>
    </p>
    <AppButton v-if="wide" variant="quiet" icon="lucide:undo-2" label="Undo" :disabled="changes === 0 || working" data-undo @click="$emit('undo')" />
    <AppIconButton v-else full icon="lucide:undo-2" label="Undo" :disabled="changes === 0 || working" data-undo @click="$emit('undo')" />
    <AppButton v-if="wide" variant="quiet" label="Cancel" :to="back" />
    <AppButton type="submit" label="Save" aria-label="Save recipe" :loading="working" />
  </div>
</template>
