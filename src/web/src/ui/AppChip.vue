<script setup lang="ts">
import { computed } from 'vue'
import UBadge from '@nuxt/ui/components/Badge.vue'
import type { AppIconName } from './icons'

const props = withDefaults(
  defineProps<{
    label: string
    tone?: 'neutral' | 'good' | 'caution' | 'bad'
    icon?: AppIconName
  }>(),
  { tone: 'neutral' },
)

const toneClass = computed(
  () =>
    ({
      neutral: 'bg-sunken text-ink ring-line',
      good: 'bg-tone-good text-tone-good-ink ring-tone-good-line',
      caution: 'bg-tone-caution text-tone-caution-ink ring-tone-caution-line',
      bad: 'bg-tone-bad text-tone-bad-ink ring-tone-bad-line',
    })[props.tone],
)
</script>

<template>
  <UBadge :label="props.label" :icon="props.icon" color="neutral" variant="outline" size="lg" :class="toneClass" />
</template>
