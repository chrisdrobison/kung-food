<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { formatAmountField, formatGigabytesField, parseAmountField, parseGigabytesField } from '@/features/admin/adminAmountText'
import {
  budgetInfoLabel,
  budgetInfoText,
  budgetSentence,
  budgetTitle,
  ceilingInfoLabel,
  ceilingInfoText,
  ceilingTitle,
  formatSpentSoFar,
  loadFailedText,
  noLimitLabel,
  pageName,
  saveLabel,
  savedText,
  storageInfoLabel,
  storageInfoText,
  storageSentence,
  storageTitle,
} from '@/features/admin/adminLimitsText'
import { formatNamedFailure } from '@/features/admin/adminChangeText'
import { loadAdminOverview } from '@/features/admin/adminOverviewSource'
import { loadAdminSettings, saveAdminSettings, type AdminSettingsValues } from '@/features/admin/adminSettingsSource'
import { toFailure } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'

const toast = useAppToast()
const saved = ref<AdminSettingsValues | null>(null)
const spent = ref<number | string | null>(null)
const budget = ref('')
const storage = ref('')
const ceiling = ref('')
const noLimit = ref(false)
const loadFailed = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)
const saving = ref(false)
let left = false
onBeforeUnmount(() => (left = true))

const writeBudget = (s: AdminSettingsValues) => formatAmountField(s.modelBudgetUsd)
const writeStorage = (s: AdminSettingsValues) => (s.storageQuotaMb === null ? '' : formatGigabytesField(s.storageQuotaMb))
const writeCeiling = (s: AdminSettingsValues) => (s.modelCeilingUsd === null ? '' : formatAmountField(s.modelCeilingUsd))

function fillFields(settings: AdminSettingsValues) {
  saved.value = settings
  budget.value = writeBudget(settings)
  storage.value = writeStorage(settings)
  ceiling.value = writeCeiling(settings)
  noLimit.value = settings.storageQuotaMb === null
}

/** Takes what was saved as loaded, writing again only the fields that still hold what was sent. */
function fillSentFields(settings: AdminSettingsValues, sent: { budget: string; storage: string; ceiling: string }) {
  saved.value = settings
  if (budget.value === sent.budget) budget.value = writeBudget(settings)
  if (storage.value === sent.storage) storage.value = writeStorage(settings)
  if (ceiling.value === sent.ceiling) ceiling.value = writeCeiling(settings)
}

/** What Save would send, or null while a field is not valid. A field nobody changed sends what was loaded. */
const values = computed<AdminSettingsValues | null>(() => {
  const loaded = saved.value
  if (!loaded) return null
  const modelBudgetUsd = budget.value === writeBudget(loaded) ? loaded.modelBudgetUsd : parseAmountField(budget.value)
  const storageQuotaMb = noLimit.value
    ? null
    : storage.value === writeStorage(loaded) && loaded.storageQuotaMb !== null
      ? loaded.storageQuotaMb
      : parseGigabytesField(storage.value)
  const modelCeilingUsd =
    ceiling.value === writeCeiling(loaded) ? loaded.modelCeilingUsd : ceiling.value.trim() === '' ? null : (parseAmountField(ceiling.value) ?? undefined)
  if (modelBudgetUsd === null || (!noLimit.value && storageQuotaMb === null) || modelCeilingUsd === undefined) return null
  return { modelBudgetUsd, storageQuotaMb, modelCeilingUsd }
})

const maySave = computed(() => {
  const next = values.value
  const loaded = saved.value
  return (
    !!next &&
    !!loaded &&
    (next.modelBudgetUsd !== loaded.modelBudgetUsd || next.storageQuotaMb !== loaded.storageQuotaMb || next.modelCeilingUsd !== loaded.modelCeilingUsd)
  )
})

onMounted(async () => {
  try {
    fillFields(await loadAdminSettings())
  } catch {
    loadFailed.value = true
    return
  }
  try {
    spent.value = (await loadAdminOverview()).spendUsd
  } catch {
    spent.value = null
  }
})

async function save() {
  const next = values.value
  if (saving.value || !maySave.value || !next) return
  saving.value = true
  failure.value = null
  const sent = { budget: budget.value, storage: storage.value, ceiling: ceiling.value }
  try {
    await saveAdminSettings(next)
    fillSentFields(next, sent)
    toast.say(savedText)
  } catch (error) {
    const message = toFailure(error).message
    if (left) toast.fail(formatNamedFailure(pageName, message))
    else failure.value = message
  }
  saving.value = false
}
</script>

<template>
  <div class="max-w-180">
    <h1 class="text-title font-semibold">{{ pageName }}</h1>
    <AppAlert v-if="loadFailed" class="mt-3" tone="caution">{{ loadFailedText }}</AppAlert>
    <form v-else-if="saved" class="mt-5" @submit.prevent="save">
      <div class="divide-y divide-line border-y border-line">
        <section class="flex flex-col gap-3 py-4 md:flex-row md:items-center md:justify-between" data-limit="budget">
          <div class="min-w-0">
            <div class="flex items-center gap-1">
              <h2 class="font-sans text-base font-semibold">{{ budgetTitle }}</h2>
              <AppInfo :label="budgetInfoLabel">{{ budgetInfoText }}</AppInfo>
            </div>
            <p class="text-[0.9375rem] text-ink-muted">{{ budgetSentence }}</p>
          </div>
          <AppField v-model="budget" class="w-32 shrink-0" :label="budgetTitle" hide-label prefix="$" inputmode="decimal" name="budget" />
        </section>
        <section class="flex flex-col gap-3 py-4 md:flex-row md:items-center md:justify-between" data-limit="storage">
          <div class="min-w-0">
            <div class="flex items-center gap-1">
              <h2 class="font-sans text-base font-semibold">{{ storageTitle }}</h2>
              <AppInfo :label="storageInfoLabel">{{ storageInfoText }}</AppInfo>
            </div>
            <p class="text-[0.9375rem] text-ink-muted">{{ storageSentence }}</p>
          </div>
          <div class="w-32 shrink-0 space-y-1">
            <AppField v-model="storage" :label="`${storageTitle}, in GB`" hide-label suffix="GB" inputmode="decimal" name="storage" :disabled="noLimit" />
            <AppCheckbox v-model="noLimit" :label="noLimitLabel" />
          </div>
        </section>
        <section class="flex flex-col gap-3 py-4 md:flex-row md:items-center md:justify-between" data-limit="ceiling">
          <div class="min-w-0">
            <div class="flex items-center gap-1">
              <h2 class="font-sans text-base font-semibold">{{ ceilingTitle }}</h2>
              <AppInfo :label="ceilingInfoLabel">{{ ceilingInfoText }}</AppInfo>
            </div>
            <p v-if="spent !== null" class="text-[0.9375rem] text-ink-muted">{{ formatSpentSoFar(spent) }}</p>
          </div>
          <AppField v-model="ceiling" class="w-32 shrink-0" :label="ceilingTitle" hide-label prefix="$" inputmode="decimal" name="ceiling" />
        </section>
      </div>
      <AppButton class="mt-4 px-7!" type="submit" :label="saveLabel" :loading="saving" :disabled="!maySave" />
    </form>
  </div>
</template>
