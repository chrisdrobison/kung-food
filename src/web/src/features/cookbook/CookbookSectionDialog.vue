<script setup lang="ts">
import { ref, watch } from 'vue'
import { ApiProblem } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { getFailureMessage } from './cookbookSource'

const props = defineProps<{
  /** The section being renamed; absent when making one. */
  section?: { id: string; name: string } | null
  /** Makes or renames the section; a refusal is thrown. */
  submit: (name: string) => Promise<unknown>
  /** Where focus goes once the dialog has closed after a save. */
  focusAfter?: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })

const name = ref('')
const nameError = ref<string | undefined>()
const problem = ref<string | null>(null)
useErrorToast(problem)
const working = ref(false)
const saved = ref(false)

watch(open, (now) => {
  if (!now) return
  saved.value = false
  name.value = props.section?.name ?? ''
  nameError.value = undefined
  problem.value = null
})

const focusAfterClose = () => (saved.value ? props.focusAfter?.() : undefined)

async function save() {
  if (working.value) return
  nameError.value = undefined
  problem.value = null
  working.value = true
  try {
    await props.submit(name.value)
    saved.value = true
    open.value = false
  } catch (error) {
    const type = error instanceof ApiProblem ? (error.type?.split(':').pop() ?? '') : ''
    const message = getFailureMessage(toFailure(error))
    if (type === 'cookbook-section-name-invalid' || type === 'cookbook-section-name-taken') nameError.value = message
    else problem.value = message
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" :title="section ? 'Rename section' : 'New section'" :focus-after-close="focusAfterClose">
    <div class="space-y-4" data-section-form>
      <AppField v-model="name" label="Name" name="section-name" autocomplete="off" :error="nameError" @keydown.enter.prevent="save" />
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="open = false" />
      <AppButton :label="section ? 'Save' : 'Add section'" :loading="working" data-section-save @click="save" />
    </template>
  </AppDialog>
</template>
