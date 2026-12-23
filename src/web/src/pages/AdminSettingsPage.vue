<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { loadAdminSettings, saveAdminSettings } from '@/features/admin/adminSettingsSource'
import {
  ceilingFieldLabel,
  ceilingInfoLabel,
  ceilingInfoText,
  parseCeilingField,
  ceilingSentence,
  ceilingTitle,
  fieldLabel,
  infoLabel,
  infoText,
  loadFailedText,
  parseMegabytesField,
  noLimitLabel,
  quotaFieldLabel,
  quotaInfoLabel,
  quotaInfoText,
  quotaSentence,
  quotaTitle,
  saveLabel,
  savedText,
  sectionSentence,
  sectionTitle,
} from '@/features/admin/adminSettingsText'
import { formatAmountField, parseAmountField } from '@/features/admin/adminHouseholdsText'
import { toFailure } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'

const toast = useAppToast()
const field = ref('')
const quotaField = ref('')
const ceilingField = ref('')
const noLimit = ref(false)
const loaded = ref(false)
const loadFailed = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)
const saving = ref(false)
const amount = computed(() => parseAmountField(field.value))
const megabytes = computed(() => parseMegabytesField(quotaField.value))
const ceiling = computed(() => parseCeilingField(ceilingField.value))
const valid = computed(() => amount.value !== null && (noLimit.value || megabytes.value !== null) && ceiling.value !== undefined)

onMounted(async () => {
  try {
    const settings = await loadAdminSettings()
    field.value = formatAmountField(settings.modelBudgetUsd)
    noLimit.value = settings.storageQuotaMb === null
    quotaField.value = settings.storageQuotaMb === null ? '' : String(settings.storageQuotaMb)
    ceilingField.value = settings.modelCeilingUsd === null ? '' : formatAmountField(settings.modelCeilingUsd)
    loaded.value = true
  } catch {
    loadFailed.value = true
  }
})

async function save() {
  if (saving.value || !valid.value) return
  saving.value = true
  failure.value = null
  try {
    await saveAdminSettings({ modelBudgetUsd: amount.value!, storageQuotaMb: noLimit.value ? null : megabytes.value, modelCeilingUsd: ceiling.value ?? null })
    toast.say(savedText)
  } catch (error) {
    failure.value = toFailure(error).message
  }
  saving.value = false
}
</script>

<template>
  <div>
    <h1 class="text-title font-semibold">Settings</h1>
    <AppAlert v-if="loadFailed" class="mt-3" tone="caution">{{ loadFailedText }}</AppAlert>
    <form v-else-if="loaded" class="mt-3 grid max-w-md gap-6" @submit.prevent="save">
      <section class="grid gap-3" data-model-budget>
        <div class="flex items-center gap-1">
          <h2 class="font-semibold">{{ sectionTitle }}</h2>
          <AppInfo :label="infoLabel">{{ infoText }}</AppInfo>
        </div>
        <p>{{ sectionSentence }}</p>
        <AppField v-model="field" :label="fieldLabel" suffix="USD" inputmode="decimal" />
      </section>
      <section class="grid gap-3" data-storage-quota>
        <div class="flex items-center gap-1">
          <h2 class="font-semibold">{{ quotaTitle }}</h2>
          <AppInfo :label="quotaInfoLabel">{{ quotaInfoText }}</AppInfo>
        </div>
        <p>{{ quotaSentence }}</p>
        <AppField v-model="quotaField" :label="quotaFieldLabel" suffix="MB" inputmode="numeric" :disabled="noLimit" />
        <AppCheckbox v-model="noLimit" :label="noLimitLabel" />
      </section>
      <section class="grid gap-3" data-model-ceiling>
        <div class="flex items-center gap-1">
          <h2 class="font-semibold">{{ ceilingTitle }}</h2>
          <AppInfo :label="ceilingInfoLabel">{{ ceilingInfoText }}</AppInfo>
        </div>
        <p>{{ ceilingSentence }}</p>
        <AppField v-model="ceilingField" :label="ceilingFieldLabel" suffix="USD" inputmode="decimal" />
      </section>
      <div><AppButton type="submit" :label="saveLabel" :loading="saving" :disabled="!valid" /></div>
    </form>
  </div>
</template>
