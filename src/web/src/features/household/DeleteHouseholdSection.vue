<script setup lang="ts">
import { computed, ref } from 'vue'
import AccountSection from '@/features/account/AccountSection.vue'
import { useOnline } from '@/features/export/useOnline'
import AppButton from '@/ui/AppButton.vue'
import DeleteHouseholdDialog from './DeleteHouseholdDialog.vue'
import { deleteHouseholdLabel, sectionText, sectionTitle } from './householdDeletionText'
import type { HouseholdView } from './useAccountHousehold'

const props = defineProps<{ view: HouseholdView; offline?: boolean }>()

const online = useOnline()
const open = ref(false)

const household = computed(() => props.view.household)
const blocked = computed(() => !!props.offline || !online.value)
</script>

<template>
  <AccountSection v-if="household?.role === 'Owner'" id="delete-household" :title="sectionTitle" data-delete-household>
    <div class="flex min-h-(--kf-row) flex-wrap items-center justify-between gap-3">
      <p class="min-w-0 flex-1 basis-56 text-ink-muted">{{ sectionText }}</p>
      <AppButton variant="danger" :label="deleteHouseholdLabel" :disabled="blocked" data-delete-household-open @click="open = true" />
    </div>
    <DeleteHouseholdDialog v-if="open" v-model:open="open" :household-id="household.id" :after-change="() => view.load()" />
  </AccountSection>
</template>
