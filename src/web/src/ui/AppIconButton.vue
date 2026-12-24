<script setup lang="ts">
import { computed } from 'vue'
import UButton from '@nuxt/ui/components/Button.vue'
import type { ButtonProps } from '@nuxt/ui'
import type { AppIconName } from './icons'

const props = withDefaults(
  defineProps<{
    icon: AppIconName
    label: string
    variant?: 'quiet' | 'secondary' | 'danger' | 'primary' | 'picture'
    /** As tall as a full-size button, for an icon that stands in for one. */
    full?: boolean
    /** A small number on the corner, for how many things the button has switched on. */
    badge?: number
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
      return { color: 'neutral', variant: 'outline', extra: 'ring-edge' } as const
    case 'primary':
      return { color: 'primary', variant: 'solid', extra: '' } as const
    case 'picture':
      return { color: 'neutral', variant: 'ghost', extra: 'bg-(--kf-on-picture) text-(--kf-on-picture-ink) hover:bg-(--kf-on-picture)/85 active:bg-(--kf-on-picture)/85' } as const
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
    :class="[
      'kf-hit relative justify-center',
      props.full ? 'min-h-(--kf-control) min-w-(--kf-control)' : 'min-h-(--kf-control-sm) min-w-(--kf-control-sm)',
      style.extra,
    ]"
    @click="emit('click', $event)"
  >
    <span
      v-if="props.badge"
      aria-hidden="true"
      class="absolute -top-1 -right-1 min-w-4 rounded-full bg-primary px-1 text-center text-[0.625rem] leading-4 font-semibold text-(--kf-on-primary)"
    >
      {{ props.badge }}
    </span>
  </UButton>
</template>
