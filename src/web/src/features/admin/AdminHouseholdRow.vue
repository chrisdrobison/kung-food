<script setup lang="ts">
import type { AdminHousehold } from '@/api'
import AppChip from '@/ui/AppChip.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppMeter from '@/ui/AppMeter.vue'
import { deletingChip, formatAiUse, formatOwnersAndMembers, formatStorageUse, suspendedChip } from './adminHouseholdsText'

defineProps<{ household: AdminHousehold; open: boolean }>()
const emit = defineEmits<{ open: [] }>()
</script>

<template>
  <button
    type="button"
    :aria-current="open ? 'true' : undefined"
    class="-mx-2.5 flex w-[calc(100%+1.25rem)] cursor-pointer items-center gap-3 px-2.5 py-3 text-left"
    :class="open ? 'bg-accent-soft' : 'hover:bg-tint'"
    :data-row="household.id"
    data-household
    @click="emit('open')"
  >
    <span class="grid min-w-0 flex-1 grid-cols-2 items-center gap-x-4.5 gap-y-1.5 md:grid-cols-[minmax(0,1fr)_9rem_8.5rem]">
      <span class="col-span-2 min-w-0 md:col-span-1">
        <span class="flex flex-wrap items-center gap-x-2">
          <strong class="[overflow-wrap:anywhere]">{{ household.name }}</strong>
          <AppChip v-if="household.deleting" :label="deletingChip" tone="caution" />
          <AppChip v-else-if="household.suspended" :label="suspendedChip" tone="caution" />
        </span>
        <span class="block text-sm text-ink-muted [overflow-wrap:anywhere]">{{ formatOwnersAndMembers(household) }}</span>
      </span>
      <span class="block space-y-1.5 text-sm" data-household-ai-use>
        <span class="block">{{ formatAiUse(household) }}</span>
        <AppMeter :used="Number(household.spentUsd)" :limit="Number(household.budgetUsd)" :use="household.budgetUse" />
      </span>
      <span class="block space-y-1.5 text-sm" data-household-storage-use>
        <span class="block">{{ formatStorageUse(household) }}</span>
        <AppMeter
          v-if="household.storageQuotaBytes !== null"
          :used="Number(household.storageUsedBytes)"
          :limit="Number(household.storageQuotaBytes)"
          :use="household.storageUse"
        />
        <span v-else class="block h-1" />
      </span>
    </span>
    <AppIcon name="lucide:chevron-right" class="size-5 shrink-0 text-ink-muted" aria-hidden="true" />
  </button>
</template>
