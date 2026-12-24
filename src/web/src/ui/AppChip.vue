<script setup lang="ts">
import { computed } from 'vue'
import UBadge from '@nuxt/ui/components/Badge.vue'
import AppIcon from './AppIcon.vue'
import type { AppIconName } from './icons'

const props = withDefaults(
  defineProps<{
    label: string
    tone?: 'neutral' | 'good' | 'caution' | 'bad'
    icon?: AppIconName
    /** Draws a × that takes the thing away, with this as its name. */
    removeLabel?: string
    removeDisabled?: boolean
    removeAttrs?: Record<string, string>
  }>(),
  { tone: 'neutral' },
)

const emit = defineEmits<{ remove: [] }>()

const fillClass = computed(
  () =>
    ({
      neutral: 'bg-sunken text-ink',
      good: 'bg-tone-good text-tone-good-ink',
      caution: 'bg-tone-caution text-tone-caution-ink',
      bad: 'bg-tone-bad text-tone-bad-ink',
    })[props.tone],
)
const lineClass = computed(() => ({ neutral: 'ring-line', good: 'ring-tone-good-line', caution: 'ring-tone-caution-line', bad: 'ring-tone-bad-line' })[props.tone])
</script>

<template>
  <span v-if="removeLabel" :class="['inline-flex max-w-full items-center rounded-full pl-4 text-[0.9375rem] font-semibold', fillClass]">
    <span class="min-w-0 py-1 [overflow-wrap:anywhere]">{{ label }}</span>
    <button
      type="button"
      class="kf-hit inline-flex min-h-(--kf-chip) min-w-(--kf-chip) shrink-0 cursor-pointer items-center justify-center rounded-full disabled:cursor-default disabled:opacity-50"
      :aria-label="removeLabel"
      :disabled="removeDisabled"
      v-bind="removeAttrs"
      @click="emit('remove')"
    >
      <AppIcon name="lucide:x" class="size-4" aria-hidden="true" />
    </button>
  </span>
  <UBadge v-else :label="props.label" :icon="props.icon" color="neutral" variant="outline" size="lg" :class="[fillClass, lineClass]" />
</template>
