<script setup lang="ts">
import { computed } from 'vue'
import AccountRow from '@/features/account/AccountRow.vue'
import AccountRows from '@/features/account/AccountRows.vue'
import AccountSection from '@/features/account/AccountSection.vue'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import AppButton from '@/ui/AppButton.vue'
import BringInArchive from './BringInArchive.vue'
import { buildHouseholdExportAddress } from './exportAddress'
import { useOnline } from './useOnline'

const props = defineProps<{ offline?: boolean }>()

const household = useHouseholdStore()
const online = useOnline()

const blocked = computed(() => props.offline || !online.value)
const address = computed(() => (household.householdId ? buildHouseholdExportAddress(household.householdId) : null))
</script>

<template>
  <AccountSection id="your-data" title="Your data" info-label="About your data" :info-attrs="{ 'data-bring-in-archive-about': '' }" data-your-data>
    <template #info>
      <p>Download everything is a zip of every recipe, saved version, photo and cookbook.</p>
      <p>The recipes, photos and cookbooks in a zip made by Download everything are added to this household when you bring it in.</p>
      <p>Nothing here is changed or replaced, and a recipe that is already here is left alone.</p>
      <p>Saved versions in the zip are not brought in.</p>
    </template>
    <AccountRows>
      <AccountRow name="Download everything">
        <template #action>
          <AppButton
            v-if="address && !blocked"
            variant="secondary"
            icon="lucide:download"
            label="Download"
            aria-label="Download everything"
            :to="address"
            external
            download
            data-download-everything
          />
          <AppButton
            v-else
            variant="secondary"
            icon="lucide:download"
            label="Download"
            aria-label="Download everything"
            disabled
            data-download-everything
            :aria-describedby="blocked ? 'download-everything-note' : undefined"
          />
        </template>
      </AccountRow>
      <BringInArchive :blocked="blocked" />
    </AccountRows>
    <p v-if="blocked" id="download-everything-note" class="mt-2 text-sm text-ink-muted" data-your-data-offline>
      Downloading and bringing in an archive need a connection.
    </p>
  </AccountSection>
</template>
