<script setup lang="ts">
import { computed } from 'vue'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import AppButton from '@/ui/AppButton.vue'
import BringInArchive from './BringInArchive.vue'
import { householdExportAddress } from './exportAddress'
import { useOnline } from './useOnline'

const props = defineProps<{ offline?: boolean }>()

const household = useHouseholdStore()
const online = useOnline()

const blocked = computed(() => props.offline || !online.value)
const address = computed(() => (household.householdId ? householdExportAddress(household.householdId) : null))
</script>

<template>
  <section aria-labelledby="your-data" class="rounded-lg border border-line bg-surface p-4 sm:p-6" data-your-data>
    <h2 id="your-data" class="text-lg font-semibold">Your data</h2>
    <p class="mt-2 text-ink-muted">
      The zip holds every recipe as a JSON-LD file other recipe apps can read, every saved version of each, every recipe photo and your cookbooks in
      order. A README inside explains each file.
    </p>
    <AppButton
      v-if="address && !blocked"
      class="mt-4"
      variant="secondary"
      label="Download everything"
      :to="address"
      external
      download
      data-download-everything
    />
    <template v-else>
      <AppButton
        class="mt-4"
        variant="secondary"
        label="Download everything"
        disabled
        data-download-everything
        aria-describedby="download-everything-note"
      />
      <p id="download-everything-note" class="mt-2 text-sm text-ink-muted">
        {{ blocked ? 'Downloading needs a connection.' : 'Getting your household ready.' }}
      </p>
    </template>
    <BringInArchive :blocked="blocked" />
  </section>
</template>
