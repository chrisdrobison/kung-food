<script setup lang="ts">
import type { CookLogVerdictKind } from '@/api'
import { verdictMarks } from '@/features/recipe/verdictMarks'
import AppIcon from '@/ui/AppIcon.vue'
import { verdictOptions } from './cookLog'

defineProps<{ name: string }>()
/** The verdict that is on, or empty for none. */
const model = defineModel<string>({ required: true })

const toggle = (verdict: CookLogVerdictKind) => (model.value = model.value === verdict ? '' : verdict)
</script>

<template>
  <div role="group" :aria-label="name" class="grid grid-cols-4 gap-2">
    <button
      v-for="option in verdictOptions"
      :key="option.value"
      type="button"
      :aria-label="`${name}: ${option.label}`"
      :aria-pressed="model === option.value"
      class="flex min-h-14.5 min-w-0 cursor-pointer flex-col items-center justify-center gap-1.5 rounded-xl border text-[0.8125rem] font-semibold"
      :class="model === option.value ? 'border-(--ui-primary) bg-primary text-(--kf-on-primary)' : 'border-edge'"
      @click="toggle(option.value)"
    >
      <AppIcon :name="verdictMarks[option.value].icon" class="size-5 shrink-0" aria-hidden="true" />
      {{ option.label }}
    </button>
  </div>
</template>
