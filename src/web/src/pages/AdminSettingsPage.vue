<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { loadModelBudget, saveModelBudget } from '@/features/admin/adminSettingsSource'
import { fieldLabel, infoLabel, infoText, loadFailedText, saveLabel, savedText, sectionSentence, sectionTitle } from '@/features/admin/adminSettingsText'
import { amountField, amountOf } from '@/features/admin/adminHouseholdsText'
import { failureOf } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useAppToast } from '@/ui/appToast'

const toast = useAppToast()
const field = ref('')
const loaded = ref(false)
const loadFailed = ref(false)
const failure = ref<string | null>(null)
const saving = ref(false)
const amount = computed(() => amountOf(field.value))

onMounted(async () => {
  try {
    field.value = amountField(await loadModelBudget())
    loaded.value = true
  } catch {
    loadFailed.value = true
  }
})

async function save() {
  if (saving.value || amount.value === null) return
  saving.value = true
  failure.value = null
  try {
    await saveModelBudget(amount.value)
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
    <section v-else-if="loaded" class="mt-3 max-w-md space-y-3" data-model-budget>
      <div class="flex items-center gap-1">
        <h2 class="font-semibold">{{ sectionTitle }}</h2>
        <AppInfo :label="infoLabel">{{ infoText }}</AppInfo>
      </div>
      <p>{{ sectionSentence }}</p>
      <form class="grid gap-3" @submit.prevent="save">
        <AppField v-model="field" :label="fieldLabel" suffix="USD" inputmode="decimal" />
        <AppAlert v-if="failure">{{ failure }}</AppAlert>
        <div><AppButton type="submit" :label="saveLabel" :loading="saving" :disabled="amount === null" /></div>
      </form>
    </section>
  </div>
</template>
