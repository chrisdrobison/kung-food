<script setup lang="ts">
import { onMounted } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import { formatDeletionNotice } from './householdDeletionText'
import { useHouseholdDeletionNotices } from './useHouseholdDeletionNotices'

const { notices, load, dismiss } = useHouseholdDeletionNotices()

onMounted(load)
</script>

<template>
  <div v-if="notices.length" class="grid gap-2 p-4 pb-0 md:px-6" data-household-deletion-notices>
    <AppAlert v-for="notice in notices" :key="notice.id" tone="caution" data-household-deletion-notice>
      <div class="flex flex-wrap items-center justify-between gap-2">
        <p class="min-w-0 break-words">{{ formatDeletionNotice(notice.householdName, notice.deletedBy) }}</p>
        <AppButton label="Dismiss" variant="secondary" @click="dismiss(notice.id)" />
      </div>
    </AppAlert>
  </div>
</template>
