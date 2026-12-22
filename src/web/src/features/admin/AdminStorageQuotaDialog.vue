<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { toFailure } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { clearOwnStorageQuota, saveStorageQuota } from './adminHouseholdsSource'
import { formatMegabytesField, saveLabel, formatStorageQuotaTitle, storageQuotaSentence, useDefaultLabel } from './adminHouseholdsText'
import { parseMegabytesField, noLimitLabel, quotaFieldLabel } from './adminSettingsText'

const props = defineProps<{ householdId: string; name: string; quotaBytes: number | string | null; hasOwnQuota: boolean }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ changed: [] }>()

const field = ref('')
const noLimit = ref(false)
const working = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)
const megabytes = computed(() => parseMegabytesField(field.value))
const valid = computed(() => noLimit.value || megabytes.value !== null)

watch(
  open,
  (now) => {
    if (!now) return
    field.value = formatMegabytesField(props.quotaBytes)
    noLimit.value = props.quotaBytes === null
    failure.value = null
  },
  { immediate: true },
)

async function run(change: () => Promise<void>) {
  if (working.value) return
  working.value = true
  failure.value = null
  try {
    await change()
  } catch (error) {
    failure.value = toFailure(error).message
    working.value = false
    return
  }
  working.value = false
  open.value = false
  emit('changed')
}

const save = () => valid.value && run(() => saveStorageQuota(props.householdId, noLimit.value ? null : megabytes.value))
const clear = () => run(() => clearOwnStorageQuota(props.householdId))
</script>

<template>
  <AppDialog v-model:open="open" :title="formatStorageQuotaTitle(name)">
    <form class="grid gap-3" @submit.prevent="save">
      <p>{{ storageQuotaSentence }}</p>
      <AppField v-model="field" :label="quotaFieldLabel" suffix="MB" inputmode="numeric" :disabled="noLimit" />
      <AppCheckbox v-model="noLimit" :label="noLimitLabel" />
    </form>
    <template #actions>
      <AppButton label="Cancel" variant="secondary" :disabled="working" @click="open = false" />
      <AppButton v-if="hasOwnQuota" :label="useDefaultLabel" variant="secondary" :disabled="working" @click="clear" />
      <AppButton :label="saveLabel" :loading="working" :disabled="!valid" @click="save" />
    </template>
  </AppDialog>
</template>
