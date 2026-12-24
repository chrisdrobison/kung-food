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
    newTab?: boolean
    variant?: 'primary' | 'secondary' | 'quiet' | 'danger' | 'cook' | 'picture' | 'caution'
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
      return { color: 'neutral', variant: 'outline', extra: 'ring-edge' } as const
    case 'quiet':
      return { color: 'neutral', variant: 'ghost', extra: '' } as const
    case 'picture':
      return { color: 'neutral', variant: 'ghost', extra: 'bg-(--kf-on-picture) text-(--kf-on-picture-ink) hover:bg-(--kf-on-picture)/85 active:bg-(--kf-on-picture)/85' } as const
    case 'caution':
      return { color: 'neutral', variant: 'outline', extra: 'bg-transparent text-(--kf-caution-ink) ring-(--kf-caution-ink)' } as const
    case 'cook':
      return { color: 'primary', variant: 'solid', extra: 'bg-cook text-(--kf-on-cook) hover:bg-cook/90 active:bg-cook/90 disabled:bg-cook aria-disabled:bg-cook' } as const
    case 'danger':
      return { color: 'error', variant: 'solid', extra: 'bg-tone-bad text-tone-bad-ink hover:bg-tone-bad-line active:bg-tone-bad-line disabled:bg-tone-bad aria-disabled:bg-tone-bad' } as const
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
      'kf-hit justify-center gap-2',
      props.small
        ? 'min-h-(--kf-control-sm) min-w-(--kf-control-sm) px-(--kf-px-sm) py-(--kf-py-sm) text-(length:--kf-control-sm-text)'
        : 'min-h-(--kf-control) min-w-(--kf-control) px-(--kf-px) py-(--kf-py) text-(length:--kf-control-text)',
      style.extra,
    ]"
    @click="emit('click', $event)"
  >
    <template v-if="$slots.default" #default><slot /></template>
  </UButton>
</template>
