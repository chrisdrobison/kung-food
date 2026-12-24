<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { ApiProblem, type HouseholdDeletionPreview } from '@/api'
import { formatNamedFailure } from '@/features/admin/adminChangeText'
import AdminSignInAgain from '@/features/admin/AdminSignInAgain.vue'
import { signInAgainType } from '@/features/admin/adminRoleText'
import { buildHouseholdExportAddress } from '@/features/export/exportAddress'
import { toFailure } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { deleteHousehold, loadHouseholdDeletionPreview } from './householdDeletionSource'
import { deleteHouseholdLabel, formatDeletionDialogTitle, downloadFirstText, downloadLabel, describeWhatIsDeleted, formatNameFieldLabel, nameMatches } from './householdDeletionText'

const props = defineProps<{ householdId: string; afterChange: () => Promise<unknown> | void }>()
const open = defineModel<boolean>('open', { default: false })
// Fixed as the dialog opens, so nothing it sends can move to another household.
const { householdId, afterChange } = props
const toast = useAppToast()
let left = false
onBeforeUnmount(() => (left = true))

const step = ref<'confirm' | 'sign-in-again'>('confirm')
const typed = ref('')
const preview = ref<HouseholdDeletionPreview | null>(null)
const working = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)

const matches = computed(() => preview.value !== null && nameMatches(typed.value, preview.value.name))

onMounted(async () => {
  try {
    preview.value = await loadHouseholdDeletionPreview(householdId)
  } catch (error) {
    failure.value = toFailure(error).message
  }
})

async function attempt() {
  const name = preview.value?.name ?? ''
  try {
    await deleteHousehold(householdId, typed.value)
  } catch (error) {
    if (error instanceof ApiProblem && error.type === signInAgainType) return 'sign-in-again' as const
    const message = toFailure(error).message
    if (left) toast.fail(formatNamedFailure(name, message))
    else failure.value = message
    return 'failed' as const
  }
  if (!left) open.value = false
  await afterChange()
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
      <AppButton label="Cancel" variant="secondary" :disabled="working" @click="open = false" />
      <AppButton :label="deleteHouseholdLabel" variant="danger" :disabled="!matches" :loading="working" @click="confirm" />
    </template>
  </AppDialog>
  <AdminSignInAgain v-else v-model:open="open" v-model:failure="failure" :attempt="attempt" />
</template>
