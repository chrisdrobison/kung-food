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
      <p>Download everything saves one zip file with your recipes, their earlier versions, photos, cookbooks and the record of what you cooked. Keep it as a backup, or use it to move your recipes to another household or server. Your meal plan, shopping list, pantry and the people who eat here are not in it.</p>
      <p>Bring in an archive adds the contents of a zip like that to this household. Nothing here is overwritten: a recipe that is exactly the same is skipped, and one you have changed since comes in as a second copy. Earlier versions are not brought in.</p>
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
