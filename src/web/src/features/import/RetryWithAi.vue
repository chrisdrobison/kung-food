<script setup lang="ts">
import { ref } from 'vue'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { readImportWithAiOf } from './importSource'

const props = defineProps<{ importId: string }>()
const emit = defineEmits<{ read: [] }>()

const open = ref(false)
const working = ref(false)
const problem = ref<string>()
useErrorToast(problem, 'The recipe was not read again')

function ask() {
  problem.value = undefined
  open.value = true
}

async function retry() {
  working.value = true
  problem.value = undefined
  try {
    await readImportWithAiOf(props.importId)
    open.value = false
    emit('read')
  } catch (error) {
    const failure = toFailure(error)
    problem.value = failure.kind === 'unreachable' ? 'Retrying with AI needs a connection.' : failure.message
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppButton variant="secondary" label="Retry with AI" data-retry-with-ai @click="ask" />
  <AppDialog v-model:open="open" title="Retry with AI?">
    <div class="space-y-3">
      <p>AI reads the ingredients and steps again, and your changes on this page are lost.</p>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="open = false" />
      <AppButton label="Retry" :loading="working" data-retry-with-ai-confirm @click="retry" />
    </template>
  </AppDialog>
</template>
