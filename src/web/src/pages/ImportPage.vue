<script setup lang="ts">
import ImportScreen from '@/features/import/ImportScreen.vue'

defineProps<{ importId: string }>()
</script>

<template>
  <ImportScreen :key="importId" :import-id="importId" />
</template>
