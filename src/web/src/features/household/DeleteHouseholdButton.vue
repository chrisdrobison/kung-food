<script setup lang="ts">
import { computed, ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import DeleteHouseholdDialog from './DeleteHouseholdDialog.vue'
import { deleteHouseholdLabel } from './householdDeletionText'
import type { HouseholdView } from './useAccountHousehold'

const props = defineProps<{ view: HouseholdView; offline?: boolean }>()

const open = ref(false)
const household = computed(() => props.view.household)
</script>

<template>
  <div v-if="household?.role === 'Owner'" data-delete-household>
    <AppButton variant="quiet" class="text-tone-bad-ink" :label="deleteHouseholdLabel" :disabled="offline" data-delete-household-open @click="open = true" />
    <DeleteHouseholdDialog v-if="open" v-model:open="open" :household-id="household.id" :after-change="() => view.load()" />
  </div>
</template>
