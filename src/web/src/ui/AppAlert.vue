<script setup lang="ts">
import { computed } from 'vue'
import AppIcon from './AppIcon.vue'
import type { AppIconName } from './icons'

const props = withDefaults(defineProps<{ tone?: 'bad' | 'caution'; title?: string }>(), { tone: 'bad' })

const icon = computed<AppIconName>(() => (props.tone === 'bad' ? 'lucide:triangle-alert' : 'lucide:info'))
const toneClass = computed(() =>
  props.tone === 'bad'
    ? 'bg-tone-bad text-tone-bad-ink border-tone-bad-line'
    : 'bg-tone-caution text-tone-caution-ink border-tone-caution-line',
)
</script>

<template>
  <div :role="tone === 'bad' ? 'alert' : 'status'" class="flex gap-3 rounded-lg border p-3" :class="toneClass">
    <AppIcon :name="icon" class="mt-0.5 size-5 shrink-0" aria-hidden="true" />
    <div class="min-w-0">
      <p v-if="title" class="font-semibold">{{ title }}</p>
      <div><slot /></div>
    </div>
  </div>
</template>
