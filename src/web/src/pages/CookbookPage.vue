<script setup lang="ts">
import { useRoute } from 'vue-router'
import CookbookView from '@/features/cookbook/CookbookView.vue'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { useCookbookRead } from '@/features/cookbook/useCookbooks'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const { status, data, failure, retry } = useCookbookRead(String(useRoute().params.cookbookId))
</script>

<template>
  <div v-if="status === 'ready' && data" :key="data.id">
    <CookbookView :cookbook="data" />
  </div>
  <div v-else class="p-4 md:p-6">
    <p v-if="status === 'loading'" class="text-ink-muted">Loading the cookbook…</p>
    <div v-else class="space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load this cookbook">{{ failure ? getFailureMessage(failure) : '' }}</AppAlert>
      <div class="flex gap-3">
        <AppButton variant="secondary" label="Try again" @click="retry" />
        <AppButton variant="quiet" label="All cookbooks" to="/cookbooks" />
      </div>
    </div>
  </div>
</template>
