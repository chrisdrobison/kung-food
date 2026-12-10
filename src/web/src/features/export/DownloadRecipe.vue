<script setup lang="ts">
import { computed } from 'vue'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import AppButton from '@/ui/AppButton.vue'
import { recipeExportAddress } from './exportAddress'
import { useOnline } from './useOnline'

const props = defineProps<{ recipeId: string; offline?: boolean }>()

const household = useHouseholdStore()
const online = useOnline()

const blocked = computed(() => props.offline || !online.value)
const address = computed(() => (household.householdId ? recipeExportAddress(household.householdId, props.recipeId) : null))
</script>

<template>
  <section v-if="address" aria-label="Download this recipe" class="mt-8 border-t border-line pt-4" data-recipe-download>
    <AppButton
      v-if="!blocked"
      variant="quiet"
      label="Download recipe"
      :to="address"
      external
      download
      data-download-recipe
      aria-describedby="download-recipe-note"
    />
    <AppButton v-else variant="quiet" label="Download recipe" disabled data-download-recipe aria-describedby="download-recipe-note" />
    <p id="download-recipe-note" class="text-sm text-ink-muted">
      <template v-if="blocked">Downloading needs a connection.</template>
      <template v-else>A JSON-LD file that other recipe apps can read.</template>
    </p>
  </section>
</template>
