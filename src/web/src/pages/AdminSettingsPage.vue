<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { loadAdminSettings, saveAdminSettings } from '@/features/admin/adminSettingsSource'
import {
  fieldLabel,
  infoLabel,
  infoText,
  loadFailedText,
  megabytesOf,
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
import { amountField, amountOf } from '@/features/admin/adminHouseholdsText'
import { failureOf } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useAppToast } from '@/ui/appToast'

const toast = useAppToast()
const field = ref('')
const quotaField = ref('')
const noLimit = ref(false)
const loaded = ref(false)
const loadFailed = ref(false)
const failure = ref<string | null>(null)
const saving = ref(false)
const amount = computed(() => amountOf(field.value))
const megabytes = computed(() => megabytesOf(quotaField.value))
const valid = computed(() => amount.value !== null && (noLimit.value || megabytes.value !== null))

onMounted(async () => {
  try {
    const settings = await loadAdminSettings()
    field.value = amountField(settings.modelBudgetUsd)
    noLimit.value = settings.storageQuotaMb === null
    quotaField.value = settings.storageQuotaMb === null ? '' : String(settings.storageQuotaMb)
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
    await saveAdminSettings({ modelBudgetUsd: amount.value!, storageQuotaMb: noLimit.value ? null : megabytes.value })
    toast.say(savedText)
  } catch (error) {
    failure.value = failureOf(error).message
  }
  saving.value = false
}
</script>

<template>
  <div>
    <h1 class="text-2xl font-semibold">Settings</h1>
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
      <AppAlert v-if="failure">{{ failure }}</AppAlert>
      <div><AppButton type="submit" :label="saveLabel" :loading="saving" :disabled="!valid" /></div>
    </form>
  </div>
</template>
