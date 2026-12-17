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
    /** Opens the link in a new tab. */
    newTab?: boolean
    variant?: 'primary' | 'secondary' | 'quiet' | 'danger'
    small?: boolean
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
      return { color: 'neutral', variant: 'outline', extra: 'ring-default' } as const
    case 'quiet':
      return { color: 'neutral', variant: 'ghost', extra: '' } as const
    case 'danger':
      return { color: 'error', variant: 'solid', extra: '' } as const
    default:
      return { color: 'primary', variant: 'solid', extra: '' } as const
  }
})
</script>

<template>
  <UButton
    :label="props.label"
    :to="props.to"
    :external="props.external"
    :target="props.newTab ? '_blank' : undefined"
    :icon="props.icon"
    :type="props.type"
    :disabled="props.disabled"
    :loading="props.loading"
    :color="style.color"
    :variant="style.variant"
    size="md"
    :ui="{ leadingIcon: 'size-(--kf-icon)', trailingIcon: 'size-(--kf-icon)' }"
    :class="[
      'kf-hit justify-center gap-2 px-(--kf-px) text-(length:--kf-control-text)',
      props.small ? 'min-h-(--kf-control-sm) min-w-(--kf-control-sm) py-(--kf-py-sm)' : 'min-h-(--kf-control) min-w-(--kf-control) py-(--kf-py)',
      style.extra,
    ]"
    @click="emit('click', $event)"
  >
    <template v-if="$slots.default" #default><slot /></template>
  </UButton>
</template>
