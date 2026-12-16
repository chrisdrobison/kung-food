<script setup lang="ts">
import { computed } from 'vue'

const props = withDefaults(
  defineProps<{
    label: string
    /** The button's whole name, such as "Peas: Low". */
    name: string
    tone?: 'neutral' | 'caution' | 'bad'
    disabled?: boolean
  }>(),
  { tone: 'neutral' },
)

const emit = defineEmits<{ click: [event: MouseEvent] }>()

const toneClass = computed(
  () =>
    ({
      neutral: 'bg-transparent text-ink ring-line',
      caution: 'bg-tone-caution text-tone-caution-ink ring-tone-caution-line',
      bad: 'bg-tone-bad text-tone-bad-ink ring-tone-bad-line',
    })[props.tone],
)
</script>

<template>
  <button
    type="button"
    :aria-label="name"
    :disabled="disabled"
    :class="[
      'kf-hit inline-flex min-h-(--kf-control-sm) min-w-14 shrink-0 items-center justify-center rounded-md px-2 text-(length:--kf-chip-text) font-medium ring-1 ring-inset disabled:opacity-60',
      toneClass,
    ]"
    @click="emit('click', $event)"
  >
    {{ label }}
  </button>
</template>
