<script setup lang="ts">
import { ref, watch } from 'vue'
import { toFailure } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { suspend } from './adminHouseholdsSource'
import { formatSuspendBody, suspendLabel, formatSuspendTitle } from './adminHouseholdsText'

const props = defineProps<{ householdId: string; name: string }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ changed: [] }>()

const working = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)

watch(open, (now) => {
  if (now) failure.value = null
})

async function confirm() {
  if (working.value) return
  working.value = true
  failure.value = null
  try {
    await suspend(props.householdId)
  } catch (error) {
    failure.value = toFailure(error).message
    working.value = false
    return
  }
  working.value = false
  open.value = false
  emit('changed')
}
</script>

<template>
  <AppDialog v-model:open="open" :title="formatSuspendTitle(name)">
    <p>{{ formatSuspendBody(name) }}</p>
    <template #actions>
      <AppButton label="Cancel" variant="secondary" @click="open = false" />
      <AppButton :label="suspendLabel" variant="danger" :loading="working" @click="confirm" />
    </template>
  </AppDialog>
</template>
