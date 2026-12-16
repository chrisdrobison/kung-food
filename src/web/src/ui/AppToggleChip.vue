<script setup lang="ts">
import UButton from '@nuxt/ui/components/Button.vue'
import AppIcon from './AppIcon.vue'
import type { AppIconName } from './icons'

defineProps<{ label: string; pressed: boolean; count?: number; icon?: AppIconName }>()

const emit = defineEmits<{ toggle: [] }>()
</script>

<template>
  <UButton
    type="button"
    :aria-pressed="pressed"
    :aria-label="count === undefined ? undefined : `${label} (${count})`"
    :color="pressed ? 'primary' : 'neutral'"
    :variant="pressed ? 'solid' : 'outline'"
    size="md"
    :class="[
      'kf-hit min-h-(--kf-chip) min-w-(--kf-chip) justify-center gap-2 px-(--kf-px) py-(--kf-py-sm) text-(length:--kf-chip-text)',
      pressed ? '' : 'ring-default',
    ]"
    @click="emit('toggle')"
  >
    <AppIcon v-if="icon" :name="icon" class="size-4 shrink-0" />
    <span class="break-words">{{ label }}</span>
    <span v-if="count !== undefined" class="tabular-nums opacity-80">{{ count }}</span>
  </UButton>
</template>
