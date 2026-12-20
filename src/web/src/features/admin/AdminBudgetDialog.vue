<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { failureOf } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { saveHouseholdBudget, clearOwnBudget } from './adminHouseholdsSource'
import { amountField, amountOf, budgetDialogTitle, budgetFieldLabel, budgetSentence, saveLabel, useDefaultLabel } from './adminHouseholdsText'

const props = defineProps<{ householdId: string; name: string; budgetUsd: number | string; hasOwnBudget: boolean }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ changed: [] }>()

const field = ref('')
const working = ref(false)
const failure = ref<string | null>(null)
const amount = computed(() => amountOf(field.value))

watch(
  open,
  (now) => {
    if (!now) return
    field.value = amountField(props.budgetUsd)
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
    failure.value = failureOf(error).message
    working.value = false
    return
  }
  working.value = false
  open.value = false
  emit('changed')
}

const save = () => amount.value !== null && run(() => saveHouseholdBudget(props.householdId, amount.value!))
const clear = () => run(() => clearOwnBudget(props.householdId))
</script>

<template>
  <AppDialog v-model:open="open" :title="budgetDialogTitle(name)">
    <form class="grid gap-3" @submit.prevent="save">
      <p>{{ budgetSentence }}</p>
      <AppField v-model="field" :label="budgetFieldLabel" suffix="USD" inputmode="decimal" />
      <AppAlert v-if="failure">{{ failure }}</AppAlert>
    </form>
    <template #actions>
      <AppButton label="Cancel" variant="secondary" :disabled="working" @click="open = false" />
      <AppButton v-if="hasOwnBudget" :label="useDefaultLabel" variant="secondary" :disabled="working" @click="clear" />
      <AppButton :label="saveLabel" :loading="working" :disabled="amount === null" @click="save" />
    </template>
  </AppDialog>
</template>
