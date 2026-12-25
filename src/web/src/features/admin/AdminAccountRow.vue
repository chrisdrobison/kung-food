<script setup lang="ts">
import type { AdminAccount } from '@/api'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppChip from '@/ui/AppChip.vue'
import AppIcon from '@/ui/AppIcon.vue'
import { formatHouseholdNames, pickAvatarTone } from './adminAccountsText'
import { formatLastSignInInRow } from './adminDateText'

defineProps<{ account: AdminAccount; open: boolean }>()
const emit = defineEmits<{ open: [] }>()
</script>

<template>
  <button
    type="button"
    :aria-current="open ? 'true' : undefined"
    class="-mx-2.5 flex w-[calc(100%+1.25rem)] cursor-pointer items-center gap-3 px-2.5 py-2.5 text-left"
    :class="open ? 'bg-accent-soft' : 'hover:bg-tint'"
    :data-row="account.id"
    data-account
    @click="emit('open')"
  >
    <AppAvatar class="size-9.5! text-sm!" :name="account.displayName" :tone="pickAvatarTone(account.id)" />
    <span class="grid min-w-0 flex-1 items-center gap-x-4 md:grid-cols-[minmax(0,1fr)_8.5rem_10rem]">
      <span class="min-w-0">
        <span class="flex flex-wrap items-center gap-x-2">
          <strong class="[overflow-wrap:anywhere]">{{ account.displayName }}</strong>
          <AppChip v-if="account.isInstanceAdmin" label="Admin" tone="good" />
          <AppChip v-if="account.isDisabled" label="Disabled" tone="caution" />
        </span>
        <span class="block text-sm text-ink-muted [overflow-wrap:anywhere]">{{ account.email }}</span>
      </span>
      <span class="block text-sm [overflow-wrap:anywhere]">{{ formatHouseholdNames(account.households) }}</span>
      <span class="block text-sm text-ink-muted">{{ formatLastSignInInRow(account.lastSignInAt) }}</span>
    </span>
    <AppIcon name="lucide:chevron-right" class="size-5 shrink-0 text-ink-muted" aria-hidden="true" />
  </button>
</template>
