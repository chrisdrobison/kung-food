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
      good: 'bg-forest-100 text-forest-900 ring-forest-300',
      caution: 'bg-highlight text-ink ring-saffron-600',
      bad: 'bg-red-100 text-red-900 ring-red-300',
    })[props.tone],
)
</script>

<template>
  <UBadge :label="props.label" :icon="props.icon" color="neutral" variant="outline" size="lg" :class="toneClass" />
</template>
