<script setup lang="ts">
import { ref, watch } from 'vue'
import { failureOf } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { suspend } from './adminHouseholdsSource'
import { suspendBody, suspendLabel, suspendTitle } from './adminHouseholdsText'

const props = defineProps<{ householdId: string; name: string }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ changed: [] }>()

const working = ref(false)
const failure = ref<string | null>(null)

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
    failure.value = failureOf(error).message
    working.value = false
    return
  }
  working.value = false
  open.value = false
  emit('changed')
}
</script>

<template>
  <AppDialog v-model:open="open" :title="suspendTitle(name)">
    <p>{{ suspendBody(name) }}</p>
    <AppAlert v-if="failure" class="mt-3">{{ failure }}</AppAlert>
    <template #actions>
      <AppButton label="Cancel" variant="secondary" @click="open = false" />
      <AppButton :label="suspendLabel" variant="danger" :loading="working" @click="confirm" />
    </template>
  </AppDialog>
</template>
