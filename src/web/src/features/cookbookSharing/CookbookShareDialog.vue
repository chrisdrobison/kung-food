<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import { needsConnection } from '@/features/cookbook/cookbookSource'
import { useOnline } from '@/features/export/useOnline'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { linkNotUsed, readsSince } from './sharingWords'
import { useCookbookShares } from './useCookbookShares'

const props = defineProps<{ cookbookId: string }>()
const open = defineModel<boolean>('open', { default: false })

const online = useOnline()
const root = ref<HTMLElement | null>(null)
const { shares, link, working, problem, announcement, load, make, end, copy, reset } = useCookbookShares(props.cookbookId)

watch(open, (now) => {
  if (now && online.value) void load()
  if (!now) reset()
})

async function makeAndShow() {
  await make()
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-cookbook-share-link]')?.focus()
}

const copyLink = () => copy(root.value?.querySelector<HTMLInputElement>('[data-cookbook-share-link]') ?? null)
</script>

<template>
  <AppDialog v-model:open="open" title="Share this cookbook">
    <div ref="root" class="space-y-4" data-cookbook-share>
      <p class="sr-only" role="status" aria-live="polite" data-cookbook-share-announcement>{{ announcement }}</p>
      <p>Another household can read it, and not change it.</p>

      <p v-if="!online" id="cookbook-share-offline" class="text-ink-muted" data-cookbook-share-offline>{{ needsConnection }}</p>
      <AppAlert v-if="problem" data-cookbook-share-problem>{{ problem }}</AppAlert>

      <AppButton
        label="Make a link"
        :disabled="!online"
        :loading="working"
        :aria-describedby="online ? undefined : 'cookbook-share-offline'"
        data-cookbook-share-make
        @click="makeAndShow"
      />

      <div v-if="link" class="space-y-3" data-cookbook-share-made>
        <AppField label="Link" :model-value="link" readonly autocomplete="off" :input-attrs="{ 'data-cookbook-share-link': '' }" />
        <AppButton variant="secondary" label="Copy link" data-cookbook-share-copy @click="copyLink" />
        <p class="text-ink-muted">It works once, for 7 days. You will not see it again.</p>
      </div>

      <ul v-if="shares && shares.length" class="divide-y divide-line" data-cookbook-share-list>
        <li
          v-for="share in shares"
          :key="share.id"
          class="flex items-center justify-between gap-3 py-2"
          data-cookbook-share-row
        >
          <span class="min-w-0 break-words">
            <template v-if="share.householdName && share.acceptedAt">
              <span class="block font-semibold" data-cookbook-share-household>{{ share.householdName }}</span>
              <span class="block text-sm text-ink-muted">{{ readsSince(share.acceptedAt) }}</span>
            </template>
            <span v-else-if="share.expiresAt" class="block text-sm">{{ linkNotUsed(share.expiresAt) }}</span>
          </span>
          <AppButton
            variant="quiet"
            class="shrink-0"
            :label="share.householdName ? 'Stop sharing' : 'Withdraw'"
            :aria-label="share.householdName ? `Stop sharing with ${share.householdName}` : 'Withdraw this link'"
            :disabled="!online || working"
            data-cookbook-share-end
            @click="end(share)"
          />
        </li>
      </ul>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Close" data-cookbook-share-close @click="open = false" />
    </template>
  </AppDialog>
</template>
