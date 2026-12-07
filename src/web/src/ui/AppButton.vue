<script setup lang="ts">
import UButton from '@nuxt/ui/components/Button.vue'
import type { ButtonProps } from '@nuxt/ui'

const props = defineProps<{
  label?: string
  to?: ButtonProps['to']
  variant?: ButtonProps['variant']
}>()
</script>

<template>
  <UButton :label="props.label" :to="props.to" :variant="props.variant ?? 'solid'" />
</template>
