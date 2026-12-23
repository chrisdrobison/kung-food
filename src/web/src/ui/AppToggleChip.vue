<script setup lang="ts">
import UButton from '@nuxt/ui/components/Button.vue'
import AppIcon from './AppIcon.vue'
import type { AppIconName } from './icons'

defineProps<{
  label: string
  pressed: boolean
  count?: number
  icon?: AppIconName
  /** Draws a ×: pressing the chip takes it away. */
  removable?: boolean
  disabled?: boolean
}>()

const emit = defineEmits<{ toggle: [] }>()
</script>

<template>
  <UButton
    type="button"
    :aria-pressed="pressed"
    :aria-label="count === undefined ? undefined : `${label} (${count})`"
    :color="pressed ? 'primary' : 'neutral'"
    :variant="pressed ? 'solid' : 'outline'"
    :disabled="disabled"
    size="md"
    :class="[
      'kf-hit min-h-(--kf-chip) min-w-(--kf-chip) justify-center gap-2 rounded-full px-(--kf-px) py-(--kf-py-sm) text-(length:--kf-chip-text)',
      pressed ? '' : 'ring-edge disabled:ring-line disabled:text-ink-muted',
      $slots.leading ? 'ps-1.5' : '',
    ]"
    @click="emit('toggle')"
  >
    <slot name="leading" />
    <AppIcon v-if="icon" :name="icon" class="size-4 shrink-0" />
    <span class="break-words">{{ label }}</span>
    <span v-if="count !== undefined" class="font-normal tabular-nums">{{ count }}</span>
    <AppIcon v-if="removable" name="lucide:x" class="size-4 shrink-0" />
  </UButton>
</template>
