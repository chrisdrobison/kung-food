<script setup lang="ts">
import UIcon from '@nuxt/ui/components/Icon.vue'
import type { AppIconName } from './icons'

defineProps<{ name: AppIconName }>()
</script>

<template>
  <UIcon :name="name" />
</template>
