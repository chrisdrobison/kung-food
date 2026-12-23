<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import SharedCookbookView from '@/features/cookbookSharing/SharedCookbookView.vue'
import { useSharedCookbookRead } from '@/features/cookbookSharing/useSharedCookbooks'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const { status, data, failure, retry } = useSharedCookbookRead(String(useRoute().params.cookbookId))
const notFound = computed(() => failure.value?.kind === 'notFound')
</script>

<template>
  <SharedCookbookView v-if="status === 'ready' && data" :key="data.id" :cookbook="data" />
  <div v-else class="p-4 md:p-6">
    <p v-if="status === 'loading'" class="text-ink-muted">Loading the cookbook…</p>
    <h1 v-else-if="notFound" class="text-title font-semibold" data-shared-not-found>Cookbook not found</h1>
    <div v-else class="space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load this cookbook">{{ failure ? getFailureMessage(failure) : '' }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>
    <AppButton v-if="status === 'failed'" class="mt-3" variant="quiet" label="All cookbooks" to="/cookbooks" />
  </div>
</template>
