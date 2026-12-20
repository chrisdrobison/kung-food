<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ApiProblem, type AdminHousehold } from '@/api'
import { failureOf } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AdminSignInAgain from './AdminSignInAgain.vue'
import { deleteForever } from './adminHouseholdsSource'
import { deleteBody, deleteFieldLabel, deleteHouseholdLabel, deleteTitle } from './adminHouseholdsText'
import { signInAgainType } from './adminRoleText'

const props = defineProps<{ household: AdminHousehold }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ changed: [] }>()

const step = ref<'confirm' | 'sign-in-again'>('confirm')
const typed = ref('')
const working = ref(false)
const failure = ref<string | null>(null)

const matches = computed(() => typed.value === props.household.name)

watch(open, (now) => {
  if (!now) return
  step.value = 'confirm'
  typed.value = ''
  failure.value = null
})

async function attempt() {
  try {
    await deleteForever(props.household.id, props.household.name)
  } catch (error) {
    if (error instanceof ApiProblem && error.type === signInAgainType) return 'sign-in-again' as const
    failure.value = failureOf(error).message
    return 'failed' as const
  }
  open.value = false
  emit('changed')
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
  <AppDialog v-if="step === 'confirm'" v-model:open="open" :title="deleteTitle(household.name)">
    <p>{{ deleteBody(household) }}</p>
    <AppField v-model="typed" class="mt-3" :label="deleteFieldLabel(household.name)" name="confirm-name" autocomplete="off" />
    <AppAlert v-if="failure" class="mt-3">{{ failure }}</AppAlert>
    <template #actions>
      <AppButton label="Cancel" variant="secondary" @click="open = false" />
      <AppButton :label="deleteHouseholdLabel" variant="danger" :disabled="!matches" :loading="working" @click="confirm" />
    </template>
  </AppDialog>
  <AdminSignInAgain v-else v-model:open="open" v-model:failure="failure" :attempt="attempt" />
</template>
