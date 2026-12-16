<script setup lang="ts">
import { computed } from 'vue'
import UButton from '@nuxt/ui/components/Button.vue'
import type { ButtonProps } from '@nuxt/ui'
import type { AppIconName } from './icons'

const props = withDefaults(
  defineProps<{
    icon: AppIconName
    label: string
    variant?: 'quiet' | 'secondary' | 'danger'
    to?: ButtonProps['to']
    external?: boolean
    disabled?: boolean
    loading?: boolean
  }>(),
  { variant: 'quiet' },
)

const emit = defineEmits<{ click: [event: MouseEvent] }>()

const style = computed(() => {
  switch (props.variant) {
    case 'secondary':
      return { color: 'neutral', variant: 'outline', extra: 'ring-default' } as const
    case 'danger':
      return { color: 'error', variant: 'ghost', extra: '' } as const
    default:
      return { color: 'neutral', variant: 'ghost', extra: '' } as const
  }
})
</script>

<template>
  <UButton
    :icon="props.icon"
    :aria-label="props.label"
    :title="props.label"
    :to="props.to"
    :external="props.external"
    type="button"
    :disabled="props.disabled"
    :loading="props.loading"
    :color="style.color"
    :variant="style.variant"
    size="md"
    square
    :ui="{ leadingIcon: 'size-(--kf-icon)' }"
    :class="['kf-hit min-h-(--kf-control-sm) min-w-(--kf-control-sm) justify-center', style.extra]"
    @click="emit('click', $event)"
  />
</template>
