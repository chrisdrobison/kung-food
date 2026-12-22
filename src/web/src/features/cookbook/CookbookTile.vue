<script setup lang="ts">
import { RouterLink } from 'vue-router'
import { formatNewCount } from '@/features/cookbookActivity/cookbookActivityText'

defineProps<{ to: string; name: string; count: string; from?: string; newCount?: number }>()
</script>

<template>
  <RouterLink :to="to" class="block min-h-(--kf-target) rounded-lg border border-line bg-surface p-3 no-underline">
    <span class="block text-lg font-semibold break-words text-ink">{{ name }}</span>
    <span class="block text-sm text-ink-muted" data-cookbook-row-count>{{ count }}</span>
    <span v-if="newCount" class="block text-sm font-semibold text-accent-soft-ink" data-cookbook-row-new>{{ formatNewCount(newCount) }}</span>
    <span v-if="from" class="block text-sm text-ink-muted break-words" data-cookbook-row-from>From {{ from }}</span>
  </RouterLink>
</template>
