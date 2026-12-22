<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import { needsConnection } from '@/features/cookbook/cookbookSource'
import { useOnline } from '@/features/export/useOnline'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import type { CookbookShare, ShareRole } from './cookbookSharingSource'
import PublicPageSection from './PublicPageSection.vue'
import { anotherHouseholdHeading, commentLine, editInfo, editLine, formatHouseholdLine, formatLinkLine, readLine, roleOptions } from './sharingText'
import { useCookbookShares } from './useCookbookShares'

const props = defineProps<{ cookbookId: string }>()
const open = defineModel<boolean>('open', { default: false })

const online = useOnline()
const root = ref<HTMLElement | null>(null)
const role = ref<ShareRole>('Viewer')
const { shares, link, working, loadFailure, problem, announcement, load, make, end, changeRole, copy, reset } = useCookbookShares(props.cookbookId)
useErrorToast(problem)

watch(open, (now) => {
  if (now && online.value) void load()
  if (!now) {
    reset()
    role.value = 'Viewer'
  }
})

async function makeAndShow() {
  await make(role.value)
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-cookbook-share-link]')?.focus()
}

const copyLink = () => copy(root.value?.querySelector<HTMLInputElement>('[data-cookbook-share-link]') ?? null)

const roleChoices: { role: ShareRole; label: string; icon: 'lucide:book-open' | 'lucide:message-square' | 'lucide:pencil' }[] = [
  { role: 'Viewer', label: 'Only let them read', icon: 'lucide:book-open' },
  { role: 'Commenter', label: 'Let them comment', icon: 'lucide:message-square' },
  { role: 'Editor', label: 'Let them edit', icon: 'lucide:pencil' },
]

const buildShareMenu = (share: CookbookShare): MenuItem[] => [
  ...roleChoices
    .filter((choice) => choice.role !== share.role)
    .map((choice) => ({
      label: choice.label,
      icon: choice.icon,
      disabled: !online.value || working.value,
      data: { 'data-cookbook-share-role': choice.role },
      onSelect: () => void changeRole(share, choice.role),
    })),
  {
    label: 'Stop sharing',
    icon: 'lucide:x',
    danger: true,
    disabled: !online.value || working.value,
    data: { 'data-cookbook-share-end': '' },
    onSelect: () => void end(share),
  },
]
</script>

<template>
  <AppDialog v-model:open="open" title="Share this cookbook">
    <div class="space-y-6">
      <section ref="root" class="space-y-4" aria-labelledby="another-household-heading" data-cookbook-share>
        <p class="sr-only" role="status" aria-live="polite" data-cookbook-share-announcement>{{ announcement }}</p>
        <h3 id="another-household-heading" class="font-semibold">{{ anotherHouseholdHeading }}</h3>
        <div class="space-y-2">
          <AppSegmentedControl v-model="role" label="What they can do" :options="roleOptions" data-cookbook-share-role-choice />
          <div v-if="role === 'Editor'" class="flex items-center gap-1" data-cookbook-share-edit-line>
            <p>{{ editLine }}</p>
            <AppInfo label="About editing"><p>{{ editInfo }}</p></AppInfo>
          </div>
          <p v-else-if="role === 'Commenter'" data-cookbook-share-comment-line>{{ commentLine }}</p>
          <p v-else data-cookbook-share-read-line>{{ readLine }}</p>
        </div>

        <p v-if="!online" id="cookbook-share-offline" class="text-ink-muted" data-cookbook-share-offline>{{ needsConnection }}</p>

        <AppAlert v-if="loadFailure" data-cookbook-share-load-failed>{{ loadFailure }}</AppAlert>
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
                <span class="block text-sm text-ink-muted">{{ formatHouseholdLine(share.role, share.acceptedAt) }}</span>
              </template>
              <span v-else-if="share.expiresAt" class="block text-sm">{{ formatLinkLine(share.role, share.expiresAt) }}</span>
            </span>
            <AppMenu v-if="share.householdName" :label="`More for ${share.householdName}`" :items="buildShareMenu(share)" />
            <AppButton
              v-else
              variant="quiet"
              class="shrink-0"
              label="Withdraw"
              aria-label="Withdraw this link"
              :disabled="!online || working"
              data-cookbook-share-end
              @click="end(share)"
            />
          </li>
        </ul>
      </section>
      <PublicPageSection :cookbook-id="cookbookId" :active="open" />
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Close" data-cookbook-share-close @click="open = false" />
    </template>
  </AppDialog>
</template>
