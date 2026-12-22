<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ApiProblem, type HouseholdDeletionPreview } from '@/api'
import AdminSignInAgain from '@/features/admin/AdminSignInAgain.vue'
import { signInAgainType } from '@/features/admin/adminRoleText'
import { buildHouseholdExportAddress } from '@/features/export/exportAddress'
import { toFailure } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { deleteHousehold, loadHouseholdDeletionPreview } from './householdDeletionSource'
import { deleteHouseholdLabel, formatDeletionDialogTitle, downloadFirstText, downloadLabel, describeWhatIsDeleted, formatNameFieldLabel, nameMatches } from './householdDeletionText'

const props = defineProps<{ householdId: string }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ deleted: [] }>()

const step = ref<'confirm' | 'sign-in-again'>('confirm')
const typed = ref('')
const preview = ref<HouseholdDeletionPreview | null>(null)
const working = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)

const matches = computed(() => preview.value !== null && nameMatches(typed.value, preview.value.name))

watch(
  open,
  async (now) => {
    if (!now) return
    step.value = 'confirm'
    typed.value = ''
    preview.value = null
    failure.value = null
    try {
      preview.value = await loadHouseholdDeletionPreview(props.householdId)
    } catch (error) {
      failure.value = toFailure(error).message
    }
  },
  { immediate: true },
)

async function attempt() {
  try {
    await deleteHousehold(props.householdId, typed.value)
  } catch (error) {
    if (error instanceof ApiProblem && error.type === signInAgainType) return 'sign-in-again' as const
    failure.value = toFailure(error).message
    return 'failed' as const
  }
  open.value = false
  emit('deleted')
  return 'done' as const
}

async function confirm() {
  if (working.value || !matches.value) return
  working.value = true
  failure.value = null
  const outcome = await attempt()
  working.value = false
  if (outcome === 'sign-in-again') step.value = 'sign-in-again'
}
</script>

<template>
  <AppDialog v-if="step === 'confirm'" v-model:open="open" :title="formatDeletionDialogTitle(preview?.name ?? '')">
    <template v-if="preview">
      <p data-household-gone>{{ describeWhatIsDeleted(preview) }}</p>
      <p class="mt-2">{{ downloadFirstText }}</p>
      <AppButton class="mt-2" variant="secondary" icon="lucide:download" :label="downloadLabel" :to="buildHouseholdExportAddress(householdId)" external download data-household-download />
      <AppField v-model="typed" class="mt-3" :label="formatNameFieldLabel(preview.name)" name="confirm-household-name" autocomplete="off" />
    </template>
    <template #actions>
      <AppButton label="Cancel" variant="secondary" @click="open = false" />
      <AppButton :label="deleteHouseholdLabel" variant="danger" :disabled="!matches" :loading="working" @click="confirm" />
    </template>
  </AppDialog>
  <AdminSignInAgain v-else v-model:open="open" v-model:failure="failure" :attempt="attempt" />
</template>
