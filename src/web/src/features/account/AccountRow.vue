<script setup lang="ts">
import AppIcon from '@/ui/AppIcon.vue'

defineProps<{
  row: string
  label: string
  value?: string
  /** The panel the row opens; without it the row only says its value. */
  opens?: string
  expanded?: boolean
  valueAttrs?: Record<string, string>
}>()

const emit = defineEmits<{ open: [] }>()
</script>

<template>
  <li class="border-t border-line" :data-account-row="row">
    <button
      v-if="opens"
      type="button"
      class="kf-hit flex min-h-[3.375rem] w-full cursor-pointer items-center gap-3 py-2 text-left"
      :class="expanded ? '-mx-2.5 w-[calc(100%+1.25rem)]! rounded-[10px] bg-accent-soft px-2.5' : 'hover:bg-tint'"
      :data-account-opens="opens"
      :aria-expanded="!!expanded"
      @click="emit('open')"
    >
      <span class="shrink-0 font-semibold">{{ label }}</span>
      <span class="ml-auto min-w-0 text-right [overflow-wrap:anywhere] text-ink-muted" data-row-value v-bind="valueAttrs">{{ value }}</span>
      <AppIcon name="lucide:chevron-right" class="size-5 shrink-0 text-ink-muted" aria-hidden="true" />
    </button>
    <div v-else class="flex min-h-[3.375rem] flex-wrap items-center gap-x-3 gap-y-1 py-2">
      <span class="flex shrink-0 items-center gap-1 font-semibold">{{ label }}<slot name="info" /></span>
      <span v-if="$slots.control" class="ml-auto shrink-0"><slot name="control" /></span>
      <span v-else class="ml-auto min-w-0 text-right [overflow-wrap:anywhere] text-ink-muted" data-row-value v-bind="valueAttrs">{{ value }}</span>
    </div>
  </li>
</template>
