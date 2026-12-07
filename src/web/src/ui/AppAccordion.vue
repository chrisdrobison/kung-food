<script setup lang="ts">
import UAccordion from '@nuxt/ui/components/Accordion.vue'
import type { AppIconName } from './icons'

defineProps<{
  items: { label: string; content: string; icon?: AppIconName }[]
}>()
</script>

<template>
  <UAccordion :items="items" />
</template>
