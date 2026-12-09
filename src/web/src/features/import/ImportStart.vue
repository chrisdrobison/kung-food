<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { ApiProblem } from '@/api'
import { focusFirstError } from '@/features/session/focusFirstError'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { startImportOf } from './importSource'

const router = useRouter()
const form = ref<HTMLElement | null>(null)
const url = ref('')
const error = ref<string>()
const alert = ref<string>()
const working = ref(false)

async function submit() {
  error.value = undefined
  alert.value = undefined
  if (url.value.trim() === '') {
    error.value = 'Paste the address of a recipe page.'
    return focusFirstError(form.value)
  }

  working.value = true
  try {
    const started = await startImportOf(url.value.trim())
    await router.push({ name: 'import', params: { importId: started.id } })
  } catch (failure) {
    if (failure instanceof ApiProblem && failure.type === 'urn:kungfood:problem:import-url-invalid') {
      error.value = failure.detail ?? 'This is not an address that can be imported.'
    } else {
      const reason = failureOf(failure)
      alert.value =
        reason.kind === 'unreachable' ? 'Importing needs a connection. Try again when you are back online.' : reason.message
    }
    void focusFirstError(form.value)
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div class="p-4 md:p-6">
    <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">Import a recipe</h1>
    <div class="mt-2 mb-6 h-1 w-12 rounded-full bg-highlight" />
    <form ref="form" class="space-y-6 sm:max-w-xl" novalidate @submit.prevent="submit">
      <AppAlert v-if="alert" title="The import was not started">{{ alert }}</AppAlert>
      <AppField
        v-model="url"
        label="Recipe web address"
        name="url"
        type="url"
        hint="Paste the address of a page with a recipe on it. Nothing is saved until you have reviewed it."
        autocomplete="off"
        required
        :error="error"
      />
      <div class="flex flex-wrap gap-3">
        <AppButton type="submit" label="Import recipe" :loading="working" />
        <AppButton variant="quiet" label="Cancel" to="/recipes" />
      </div>
    </form>
  </div>
</template>
