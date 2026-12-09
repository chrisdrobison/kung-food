<script setup lang="ts">
import { computed } from 'vue'
import UButton from '@nuxt/ui/components/Button.vue'
import type { ButtonProps } from '@nuxt/ui'
import type { AppIconName } from './icons'

const props = withDefaults(
  defineProps<{
    label?: string
    to?: ButtonProps['to']
    external?: boolean
    variant?: 'primary' | 'secondary' | 'quiet' | 'danger'
    icon?: AppIconName
    type?: 'button' | 'submit'
    disabled?: boolean
    loading?: boolean
  }>(),
  { variant: 'primary', type: 'button' },
)

const emit = defineEmits<{ click: [event: MouseEvent] }>()

const style = computed(() => {
  switch (props.variant) {
    case 'secondary':
      return { color: 'neutral', variant: 'outline' } as const
    case 'quiet':
      return { color: 'neutral', variant: 'ghost' } as const
    case 'danger':
      return { color: 'error', variant: 'solid' } as const
    default:
      return { color: 'primary', variant: 'solid' } as const
  }
})
</script>

<template>
  <UButton
    :label="props.label"
    :to="props.to"
    :external="props.external"
    :icon="props.icon"
    :type="props.type"
    :disabled="props.disabled"
    :loading="props.loading"
    :color="style.color"
    :variant="style.variant"
    size="xl"
    class="min-h-11 min-w-11 justify-center"
    @click="emit('click', $event)"
  />
</template>
