<script setup lang="ts">
import UButton from '@nuxt/ui/components/Button.vue'
import type { ButtonProps } from '@nuxt/ui'
import type { AppIconName } from './icons'

const props = defineProps<{
  label?: string
  to?: ButtonProps['to']
  variant?: ButtonProps['variant']
  icon?: AppIconName
}>()
</script>

<template>
  <UButton :label="props.label" :to="props.to" :icon="props.icon" :variant="props.variant ?? 'solid'" />
</template>
