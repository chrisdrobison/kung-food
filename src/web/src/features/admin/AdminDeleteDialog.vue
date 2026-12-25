<script setup lang="ts">
import { computed, onBeforeUnmount, ref } from 'vue'
import { ApiProblem, type AdminHousehold } from '@/api'
import { toFailure } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import AdminSignInAgain from './AdminSignInAgain.vue'
import { formatNamedFailure } from './adminChangeText'
import { deleteForever } from './adminHouseholdsSource'
import { formatDeleteBody, formatDeleteFieldLabel, deleteHouseholdLabel, formatDeleteTitle } from './adminHouseholdsText'
import { signInAgainType } from './adminRoleText'

const props = defineProps<{ household: AdminHousehold; afterChange: () => Promise<void> | void }>()
const open = defineModel<boolean>('open', { default: false })
// Fixed as the dialog opens, so nothing it sends can move to another household.
const { id, name } = props.household
const { afterChange } = props
const toast = useAppToast()
let left = false
onBeforeUnmount(() => (left = true))

const step = ref<'confirm' | 'sign-in-again'>('confirm')
const typed = ref('')
const working = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)

const matches = computed(() => typed.value === name)

async function attempt() {
  try {
    await deleteForever(id, name)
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
  <AppDialog v-if="step === 'confirm'" v-model:open="open" :title="formatDeleteTitle(name)">
    <p>{{ formatDeleteBody(household) }}</p>
    <AppField v-model="typed" class="mt-3" :label="formatDeleteFieldLabel(name)" name="confirm-name" autocomplete="off" />
    <template #actions>
      <AppButton label="Cancel" variant="secondary" :disabled="working" @click="open = false" />
      <AppButton :label="deleteHouseholdLabel" variant="danger" :disabled="!matches" :loading="working" @click="confirm" />
    </template>
  </AppDialog>
  <AdminSignInAgain v-else v-model:open="open" v-model:failure="failure" :attempt="attempt" />
</template>
