<script setup lang="ts">
import { RouterLink } from 'vue-router'
import AppAlert from '@/ui/AppAlert.vue'
import type { DuplicateNotice } from './duplicateNotice'

defineProps<{ notice: DuplicateNotice }>()
</script>

<template>
  <AppAlert tone="caution" :title="notice.title" data-duplicate-notice>
    <ul class="mt-1 list-disc space-y-1 pl-5">
      <li v-for="item in notice.items" :key="item.recipeId">
        <RouterLink :to="item.to" class="inline-flex min-h-(--kf-target) items-center font-medium underline">{{ item.title }}</RouterLink>
        <span class="text-ink-muted"> ({{ item.why }})</span>
      </li>
    </ul>
    <p class="mt-1">{{ notice.choices }}</p>
  </AppAlert>
</template>
