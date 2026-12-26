<script setup lang="ts">
import { computed } from 'vue'
import PanelFoot from '@/features/account/PanelFoot.vue'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import AppButton from '@/ui/AppButton.vue'
import AppInfo from '@/ui/AppInfo.vue'
import BringInArchive from './BringInArchive.vue'
import { buildHouseholdExportAddress } from './exportAddress'
import type { ArchiveRestore } from './useArchiveRestore'

const props = defineProps<{ archive: ArchiveRestore; blocked: boolean }>()

const household = useHouseholdStore()
const address = computed(() => (household.householdId ? buildHouseholdExportAddress(household.householdId) : null))
</script>

<template>
  <div data-your-data>
    <div class="flex items-center gap-1">
      <p class="text-ink-muted">A zip of your recipes, photos, cookbooks and cook log.</p>
      <AppInfo label="About your data" data-bring-in-archive-about>
        <p>Download everything saves one zip file with your recipes, their earlier versions, photos, cookbooks and the record of what you cooked. Your meal plan, shopping list, pantry and the people you cook for are not in it.</p>
        <p>Bring in an archive adds a zip like that to this household. Nothing is overwritten: a recipe that is exactly the same is skipped, and one you have changed comes in as a second copy. Earlier versions are not brought in.</p>
      </AppInfo>
    </div>
    <ul class="mt-2 divide-y divide-line border-t border-line">
      <li class="flex min-h-[3.375rem] flex-wrap items-center justify-between gap-2 py-2">
        <span class="font-semibold">Download everything</span>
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
      </li>
      <BringInArchive :archive="props.archive" :blocked="props.blocked || !address" />
    </ul>
    <p v-if="blocked" id="download-everything-note" class="mt-2 text-sm text-ink-muted" data-your-data-offline>
      Downloading and bringing in an archive need a connection.
    </p>
    <PanelFoot />
  </div>
</template>
