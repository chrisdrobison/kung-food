<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import { needsConnection } from '@/features/cookbook/cookbookSource'
import { useOnline } from '@/features/export/useOnline'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import type { CookbookShare, ShareRole } from './cookbookSharingSource'
import PublicPageSection from './PublicPageSection.vue'
import {
  anotherHouseholdHeading,
  canOptions,
  commentLine,
  editInfo,
  editLine,
  formatAddedLine,
  formatLinkLine,
  formatStopQuestion,
  readLine,
  roleOptions,
  stopWarning,
} from './sharingText'
import { useCookbookShares } from './useCookbookShares'

/** The panel that shares a cookbook: a link for another household, who has it now, and the public page. */
const props = defineProps<{ cookbookId: string; cookbookName: string }>()
const open = defineModel<boolean>('open', { default: false })

const online = useOnline()
const root = ref<HTMLElement | null>(null)
const role = ref<ShareRole>('Viewer')
const { shares, link, working, loadFailure, problem, announcement, refusals, load, make, end, changeRole, copy, reset } = useCookbookShares(props.cookbookId)
useErrorToast(problem)

const stopping = ref<CookbookShare | null>(null)
const asked = ref('')
let stopped = false

watch(
  open,
  (now) => {
    if (now && online.value) void load()
    if (!now) {
      reset()
      role.value = 'Viewer'
      stopping.value = null
    }
  },
  { immediate: true },
)

async function makeAndShow() {
  await make(role.value)
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-cookbook-share-link]')?.focus()
}

const copyLink = () => copy(root.value?.querySelector<HTMLInputElement>('[data-cookbook-share-link]') ?? null)

function askToStop(share: CookbookShare) {
  stopped = false
  asked.value = share.householdName ?? ''
  stopping.value = share
}

async function confirmStop() {
  if (!stopping.value) return
  await end(stopping.value)
  stopped = !problem.value
  stopping.value = null
}

const focusAfterStopping = () => (stopped ? root.value?.querySelector<HTMLElement>('[data-cookbook-share-make]') : null)
</script>

<template>
  <AppSidePanel v-model:open="open" beside :title="`Share ${cookbookName}`">
    <div class="space-y-5">
      <section ref="root" class="space-y-3" aria-labelledby="another-household-heading" data-cookbook-share>
        <p class="sr-only" role="status" aria-live="polite" data-cookbook-share-announcement>{{ announcement }}</p>
        <h3 id="another-household-heading" class="font-sans text-sm font-semibold">{{ anotherHouseholdHeading }}</h3>
        <div class="space-y-2">
          <AppSegmentedControl v-model="role" label="What they can do" :options="roleOptions" data-cookbook-share-role-choice />
          <div v-if="role === 'Editor'" class="flex items-center gap-1" data-cookbook-share-edit-line>
            <p class="text-ink-muted">{{ editLine }}</p>
            <AppInfo label="About editing"><p>{{ editInfo }}</p></AppInfo>
          </div>
          <p v-else-if="role === 'Commenter'" class="text-ink-muted" data-cookbook-share-comment-line>{{ commentLine }}</p>
          <p v-else class="text-ink-muted" data-cookbook-share-read-line>{{ readLine }}</p>
        </div>

        <p v-if="!online" id="cookbook-share-offline" class="text-ink-muted" data-cookbook-share-offline>{{ needsConnection }}</p>

        <AppAlert v-if="loadFailure" data-cookbook-share-load-failed>{{ loadFailure }}</AppAlert>
        <AppButton
          label="Make a link"
          icon="lucide:link"
          :disabled="!online"
          :loading="working && !stopping"
          :aria-describedby="online ? undefined : 'cookbook-share-offline'"
          data-cookbook-share-make
          @click="makeAndShow"
        />

        <div v-if="link" class="space-y-3" data-cookbook-share-made>
          <AppField label="Link" :model-value="link" readonly autocomplete="off" :input-attrs="{ 'data-cookbook-share-link': '' }" />
          <AppButton variant="secondary" label="Copy link" data-cookbook-share-copy @click="copyLink" />
          <p class="text-ink-muted">It works once, for 7 days. You will not see it again.</p>
        </div>

        <div v-if="shares && shares.length" class="pt-2">
          <h3 class="pb-2 font-sans text-sm font-semibold">Has it now</h3>
          <ul class="divide-y divide-line border-t border-line" data-cookbook-share-list>
            <li v-for="share in shares" :key="share.id" class="flex min-h-15 items-center gap-3 py-2" data-cookbook-share-row>
              <template v-if="share.householdName && share.acceptedAt">
                <div class="min-w-0 flex-1 leading-snug [overflow-wrap:anywhere]">
                  <span class="block text-[1.0625rem] font-semibold" data-cookbook-share-household>{{ share.householdName }}</span>
                  <span class="mb-2 block text-sm text-ink-muted">{{ formatAddedLine(share.acceptedAt) }}</span>
                  <AppSelect
                    :key="`${share.id}-${refusals}`"
                    :label="`What ${share.householdName} can do`"
                    hide-label
                    :options="canOptions"
                    :model-value="share.role"
                    :disabled="!online || working"
                    data-cookbook-share-can
                    @update:model-value="changeRole(share, $event as ShareRole)"
                  />
                </div>
                <AppButton
                  variant="quiet"
                  class="shrink-0 self-start text-tone-bad-ink"
                  label="Stop"
                  :aria-label="`Stop sharing with ${share.householdName}`"
                  :disabled="!online || working"
                  data-cookbook-share-stop
                  @click="askToStop(share)"
                />
              </template>
              <template v-else-if="share.expiresAt">
                <span class="min-w-0 flex-1 text-sm">{{ formatLinkLine(share.role, share.expiresAt) }}</span>
                <AppButton
                  variant="quiet"
                  class="shrink-0"
                  label="Withdraw"
                  aria-label="Withdraw this link"
                  :disabled="!online || working"
                  data-cookbook-share-end
                  @click="end(share)"
                />
              </template>
            </li>
          </ul>
        </div>
      </section>
      <PublicPageSection :cookbook-id="cookbookId" :active="open" />
    </div>
    <template #foot>
      <AppButton class="flex-1" label="Done" data-cookbook-share-close @click="open = false" />
    </template>

    <AppDialog :open="stopping !== null" :title="formatStopQuestion(asked)" :focus-after-close="focusAfterStopping" @update:open="!$event && (stopping = null)">
      <p data-cookbook-share-stop-warning>{{ stopWarning }}</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" @click="stopping = null" />
        <AppButton variant="danger" label="Stop sharing" :loading="working" :disabled="!online" data-cookbook-share-stop-confirm @click="confirmStop" />
      </template>
    </AppDialog>
  </AppSidePanel>
</template>
