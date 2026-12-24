<script setup lang="ts">
import { computed, nextTick, reactive, ref, watch } from 'vue'
import type { AdminHousehold } from '@/api'
import { toFailure } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppChoiceButtons from '@/ui/AppChoiceButtons.vue'
import AppField from '@/ui/AppField.vue'
import AppMeter from '@/ui/AppMeter.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useAppToast } from '@/ui/useAppToast'
import AdminDeleteDialog from './AdminDeleteDialog.vue'
import AdminPanelAction from './AdminPanelAction.vue'
import { formatDollars, formatUsedSize } from './adminAmountText'
import { notReadAgainText } from './adminChangeText'
import { planBudgetChange, planStorageChange, readDraft } from './adminHouseholdDraft'
import { clearOwnBudget, clearOwnStorageQuota, resume, saveHouseholdBudget, saveStorageQuota, suspend } from './adminHouseholdsSource'
import {
  deletingText,
  formatDefaultAmount,
  formatDefaultStorage,
  formatHolds,
  formatPeople,
  formatResumedToast,
  formatSince,
  formatSuspendedToast,
} from './adminHouseholdsText'
import { useChangeFailure } from './useChangeFailure'
import { useUndoOffer } from './useUndoOffer'

const props = defineProps<{
  household: AdminHousehold
  /** Reads this household and the list again; answers whether the household was read. */
  refresh: (householdId: string) => Promise<boolean>
  focusAfterClose: () => Pick<HTMLElement, 'focus'> | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })

const toast = useAppToast()
const { offerUndoFor, takeUndoFor } = useUndoOffer()
const draft = ref(readDraft(props.household))
/** The households with a change still running, and of those the ones being saved. */
const busy = reactive(new Set<string>())
const savingIds = reactive(new Set<string>())
const saving = computed(() => savingIds.has(props.household.id))
/** The draft a running save started from; a part that differs from it was typed since. */
let atSave = draft.value
const { failure, reportFailure, hasLeft } = useChangeFailure((id) => open.value && props.household.id === id)
const deleting = ref(false)
const foot = ref<HTMLElement | null>(null)

/** Writes the whole draft again from what is saved. */
function resetDraft(household: AdminHousehold) {
  draft.value = readDraft(household)
  atSave = { ...draft.value }
  failure.value = null
}

watch(open, (now) => {
  if (now) resetDraft(props.household)
  else deleting.value = false
})

// A part nobody has typed in follows what was read; a typed one stays until Save, Close or another household.
watch(
  () => props.household,
  (now, before) => {
    if (now.id !== before.id) {
      deleting.value = false
      resetDraft(now)
      return
    }
    const next = readDraft(now)
    const { budget, amount, storage, gigabytes } = draft.value
    const budgetKept = saving.value && (budget !== atSave.budget || amount !== atSave.amount)
    const storageKept = saving.value && (storage !== atSave.storage || gigabytes !== atSave.gigabytes)
    if (!budgetKept && !planBudgetChange(before, draft.value)) Object.assign(draft.value, { budget: next.budget, amount: next.amount })
    if (!storageKept && !planStorageChange(before, draft.value)) Object.assign(draft.value, { storage: next.storage, gigabytes: next.gigabytes })
  },
)

/** Writes again the parts that have nothing left to send, so they read as they were saved. */
function rewriteSavedParts() {
  const next = readDraft(props.household)
  if (!planBudgetChange(props.household, draft.value)) Object.assign(draft.value, { budget: next.budget, amount: next.amount })
  if (!planStorageChange(props.household, draft.value)) Object.assign(draft.value, { storage: next.storage, gigabytes: next.gigabytes })
}

const budgetChange = computed(() => planBudgetChange(props.household, draft.value))
const storageChange = computed(() => planStorageChange(props.household, draft.value))
const maySave = computed(
  () => (!!budgetChange.value || !!storageChange.value) && budgetChange.value !== 'invalid' && storageChange.value !== 'invalid',
)

const budgetOptions = computed(() => [
  { label: formatDefaultAmount(props.household.defaultBudgetUsd), value: 'default' },
  { label: 'Own amount', value: 'own' },
])
const storageOptions = computed(() => [
  { label: formatDefaultStorage(props.household.defaultStorageQuotaBytes ?? null), value: 'default' },
  { label: 'Own', value: 'own' },
  { label: 'No limit', value: 'none' },
])

async function save() {
  if (busy.has(props.household.id) || !maySave.value) return
  const { id, name } = props.household
  const budget = budgetChange.value
  const storage = storageChange.value
  busy.add(id)
  savingIds.add(id)
  atSave = { ...draft.value }
  failure.value = null
  let saved = false
  try {
    if (budget === 'default') await clearOwnBudget(id)
    else if (budget && budget !== 'invalid') await saveHouseholdBudget(id, budget.usd)
    if (storage === 'default') await clearOwnStorageQuota(id)
    else if (storage && storage !== 'invalid') await saveStorageQuota(id, storage.mb)
    saved = true
  } catch (error) {
    reportFailure({ id, name }, toFailure(error).message)
  }
  const read = await props.refresh(id)
  await nextTick()
  if (saved && !read) toast.fail(notReadAgainText)
  if (props.household.id === id) rewriteSavedParts()
  savingIds.delete(id)
  busy.delete(id)
}

/** Suspends or resumes; answers with the sentence of a refusal. */
async function changeSuspension(householdId: string, change: typeof suspend | typeof resume) {
  try {
    await change(householdId)
  } catch (error) {
    return toFailure(error).message
  }
  if (!(await props.refresh(householdId))) toast.fail(notReadAgainText)
  return null
}

async function toggleSuspension() {
  const { id, name, suspended } = props.household
  if (busy.has(id)) return
  busy.add(id)
  failure.value = null
  if (suspended) takeUndoFor(id)
  const problem = await changeSuspension(id, suspended ? resume : suspend)
  busy.delete(id)
  if (problem) reportFailure({ id, name }, problem)
  else if (suspended) toast.say(formatResumedToast(name))
  else offerUndoFor(id, formatSuspendedToast(name), () => changeSuspension(id, resume))
}

/** Reads the household that is now being deleted, and moves focus to Close if its panel is still open. */
const buildDeletionShower = (householdId: string) => async () => {
  takeUndoFor(householdId)
  await props.refresh(householdId)
  await nextTick()
  if (!hasLeft(householdId)) foot.value?.querySelector<HTMLElement>('[data-panel-close]')?.focus()
}
</script>

<template>
  <AppSidePanel v-model:open="open" :title="household.name" beside :focus-after-close="focusAfterClose">
    <div :key="household.id" data-household-panel>
      <dl class="divide-y divide-line border-t border-line text-[0.9375rem]">
        <div class="flex justify-between gap-3 py-2.5">
          <dt class="text-ink-muted">{{ household.ownerEmails.length > 1 ? 'Owners' : 'Owner' }}</dt>
          <dd class="min-w-0 text-right font-semibold [overflow-wrap:anywhere]">
            <span v-for="email in household.ownerEmails" :key="email" class="block">{{ email }}</span>
            <span v-if="!household.ownerEmails.length">No owner</span>
          </dd>
        </div>
        <div class="flex justify-between gap-3 py-2.5">
          <dt class="text-ink-muted">People</dt>
          <dd class="text-right font-semibold">{{ formatPeople(household) }}</dd>
        </div>
        <div class="flex justify-between gap-3 py-2.5">
          <dt class="text-ink-muted">Holds</dt>
          <dd class="text-right font-semibold">{{ formatHolds(household) }}</dd>
        </div>
        <div class="flex justify-between gap-3 py-2.5">
          <dt class="text-ink-muted">Since</dt>
          <dd class="text-right font-semibold">{{ formatSince(household.createdAt) }}</dd>
        </div>
      </dl>

      <p v-if="household.deleting" class="border-t border-line py-3 font-semibold" role="status">{{ deletingText }}</p>
      <template v-else>
        <section class="space-y-2 pt-3" data-household-ai>
          <div class="flex items-baseline justify-between gap-3">
            <h3 class="font-sans text-[0.9375rem] font-semibold">AI a month</h3>
            <p class="text-sm text-ink-muted">{{ formatDollars(household.spentUsd) }} used this month</p>
          </div>
          <AppMeter :used="Number(household.spentUsd)" :limit="Number(household.budgetUsd)" :use="household.budgetUse" />
          <AppChoiceButtons v-model="draft.budget" label="AI a month" :options="budgetOptions" />
          <template v-if="draft.budget === 'own'">
            <AppField v-model="draft.amount" label="AI a month, in dollars" hide-label prefix="$" inputmode="decimal" name="own-amount" />
            <p class="text-sm text-ink-muted">$0 turns AI off.</p>
          </template>
        </section>

        <section class="space-y-2 py-3" data-household-storage>
          <div class="flex items-baseline justify-between gap-3">
            <h3 class="font-sans text-[0.9375rem] font-semibold">Storage</h3>
            <p class="text-sm text-ink-muted">{{ formatUsedSize(household.storageUsedBytes) }} stored</p>
          </div>
          <AppMeter
            v-if="household.storageQuotaBytes !== null"
            :used="Number(household.storageUsedBytes)"
            :limit="Number(household.storageQuotaBytes)"
            :use="household.storageUse"
          />
          <AppChoiceButtons v-model="draft.storage" label="Storage" :options="storageOptions" class="[&>button]:flex-auto" />
          <AppField v-if="draft.storage === 'own'" v-model="draft.gigabytes" label="Storage, in GB" hide-label suffix="GB" inputmode="decimal" name="own-storage" />
        </section>

        <AdminPanelAction
          :title="household.suspended ? 'Resume' : 'Suspend'"
          :text="household.suspended ? 'Members can open it again.' : `Members can't open it. Nothing is deleted.`"
        >
          <!-- One button for both, so focus stays on what took the other's place. -->
          <AppButton
            variant="secondary"
            :class="household.suspended ? '' : 'text-tone-bad-ink'"
            :label="household.suspended ? 'Resume' : 'Suspend'"
            data-suspension
            @click="toggleSuspension"
          />
        </AdminPanelAction>
        <AdminPanelAction v-if="household.suspended" title="Delete for good" text="Removes its recipes, photos and files.">
          <AppButton variant="secondary" class="text-tone-bad-ink" label="Delete for good" @click="deleting = true" />
        </AdminPanelAction>
      </template>
    </div>
    <AdminDeleteDialog v-if="deleting" v-model:open="deleting" :household="household" :after-change="buildDeletionShower(household.id)" />

    <template #foot>
      <div ref="foot" class="flex w-full gap-2">
        <AppButton v-if="!household.deleting" class="flex-1" label="Save" :disabled="!maySave" :loading="saving" @click="save" />
        <AppButton :class="household.deleting ? 'flex-1' : ''" variant="secondary" label="Close" data-panel-close @click="open = false" />
      </div>
    </template>
  </AppSidePanel>
</template>
