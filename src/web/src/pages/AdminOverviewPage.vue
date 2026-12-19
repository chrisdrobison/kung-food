<script setup lang="ts">
import { onMounted, ref } from 'vue'
import type { AdminOverview } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import { loadAdminOverview } from '@/features/admin/adminOverviewSource'

const overview = ref<AdminOverview | null>(null)
const failed = ref(false)

onMounted(async () => {
  try {
    overview.value = await loadAdminOverview()
  } catch {
    failed.value = true
  }
})
</script>

<template>
  <div>
    <h1 class="text-2xl font-semibold">Overview</h1>
    <AppAlert v-if="failed" class="mt-3" tone="caution">Could not load the overview. Check your connection and reload.</AppAlert>
    <p v-else-if="overview" class="mt-3">Instance admins: {{ overview.instanceAdmins }}</p>
  </div>
</template>
