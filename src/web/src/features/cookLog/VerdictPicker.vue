<script setup lang="ts">
import type { CookLogVerdictKind } from '@/api'
import { verdictMarks } from '@/features/recipe/verdictMarks'
import AppIcon from '@/ui/AppIcon.vue'
import { verdictOptions } from './cookLog'

// `compact` shows the icons alone, at the size of a finger.
defineProps<{ name: string; compact?: boolean }>()
/** The verdict that is on, or empty for none. */
const model = defineModel<string>({ required: true })

const toggle = (verdict: CookLogVerdictKind) => (model.value = model.value === verdict ? '' : verdict)
</script>

<template>
  <div role="group" :aria-label="name" :class="compact ? 'flex gap-1' : 'grid grid-cols-4 gap-2'">
    <button
      v-for="option in verdictOptions"
      :key="option.value"
      type="button"
      :aria-label="`${name}: ${option.label}`"
      :aria-pressed="model === option.value"
      :class="[
        'flex cursor-pointer flex-col items-center justify-center gap-1.5 border text-[0.8125rem] font-semibold',
        compact ? 'size-11 shrink-0 rounded-[0.625rem]' : 'min-h-14.5 min-w-0 rounded-xl',
        model === option.value ? 'border-(--ui-primary) bg-primary text-(--kf-on-primary)' : 'border-edge',
      ]"
      @click="toggle(option.value)"
    >
      <AppIcon :name="verdictMarks[option.value].icon" class="size-5 shrink-0" aria-hidden="true" />
      <template v-if="!compact">{{ option.label }}</template>
    </button>
  </div>
</template>
