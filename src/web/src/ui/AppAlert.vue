<script setup lang="ts">
import { computed } from 'vue'
import AppIcon from './AppIcon.vue'
import type { AppIconName } from './icons'

const props = withDefaults(defineProps<{ tone?: 'bad' | 'caution' | 'good'; title?: string; icon?: AppIconName }>(), { tone: 'bad' })

const shownIcon = computed<AppIconName>(
  () => props.icon ?? (props.tone === 'bad' ? 'lucide:triangle-alert' : props.tone === 'good' ? 'lucide:check' : 'lucide:info'),
)
const toneClass = computed(
  () =>
    ({
      bad: 'bg-tone-bad text-tone-bad-ink border-tone-bad-line',
      caution: 'bg-tone-caution text-tone-caution-ink border-tone-caution-line',
      good: 'bg-tone-good text-tone-good-ink border-tone-good-line',
    })[props.tone],
)
</script>

<template>
  <div :role="tone === 'bad' ? 'alert' : 'status'" class="flex gap-3 rounded-lg border p-3" :class="toneClass">
    <AppIcon :name="shownIcon" class="mt-0.5 size-5 shrink-0" aria-hidden="true" />
    <div class="min-w-0">
      <p v-if="title" class="font-semibold">{{ title }}</p>
      <div><slot /></div>
    </div>
  </div>
</template>
