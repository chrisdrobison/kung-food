<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import CalendarFeedSection from './CalendarFeedSection.vue'

const open = defineModel<boolean>('open', { default: false })
</script>

<template>
  <AppDialog v-model:open="open" title="Calendar feed">
    <CalendarFeedSection />
    <template #actions>
      <AppButton variant="secondary" label="Close" data-calendar-close @click="open = false" />
    </template>
  </AppDialog>
</template>
