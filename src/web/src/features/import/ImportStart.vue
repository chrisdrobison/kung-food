<script setup lang="ts">
import { ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiProblem } from '@/api'
import { focusFirstError } from '@/features/session/focusFirstError'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import ImportQueue from './ImportQueue.vue'
import { fileRefusal, startFileImportOf, startImportOf, startTextImportOf, textMaxLength } from './importSource'

const router = useRouter()
const route = useRoute()
const form = ref<HTMLElement | null>(null)
const source = ref(route.query.source === 'text' ? 'text' : route.query.source === 'file' ? 'file' : 'url')
const url = ref('')
const text = ref('')
const file = ref<File | null>(null)
const error = ref<string>()
const alert = ref<string>()
const working = ref(false)

watch(
  [file, source],
  () => {
    error.value = undefined
  },
  { flush: 'sync' },
)

const sources = [
  { label: 'Web address', value: 'url' },
  { label: 'Pasted text', value: 'text' },
  { label: 'File', value: 'file' },
]

function refusal() {
  if (source.value === 'url') return url.value.trim() === '' ? 'Paste the address of a recipe page.' : undefined
  if (source.value === 'file') return fileRefusal(file.value)
  if (text.value.trim() === '') return 'Paste the text of a recipe.'
  return text.value.length > textMaxLength ? 'This text is longer than 100,000 characters. Paste a shorter one.' : undefined
}

async function submit() {
  error.value = undefined
  alert.value = undefined
  error.value = refusal()
  if (error.value) return focusFirstError(form.value)

  working.value = true
  try {
    const started =
      source.value === 'url'
        ? await startImportOf(url.value.trim())
        : source.value === 'file'
          ? await startFileImportOf(file.value!)
          : await startTextImportOf(text.value)
    await router.push({ name: 'import', params: { importId: started.id } })
  } catch (failure) {
    if (failure instanceof ApiProblem && failure.type === 'urn:kungfood:problem:import-url-invalid') {
      error.value = failure.detail ?? 'This is not an address that can be imported.'
    } else if (failure instanceof ApiProblem && failure.type === 'urn:kungfood:problem:import-text-invalid') {
      error.value = failure.detail ?? 'This is not text that can be imported.'
    } else if (
      failure instanceof ApiProblem &&
      (failure.type === 'urn:kungfood:problem:import-file-invalid' || failure.type === 'urn:kungfood:problem:import-file-too-large')
    ) {
      error.value = failure.detail ?? 'This is not a file that can be imported.'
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
      <AppSegmentedControl v-model="source" label="What to import from" :options="sources" />
      <AppField
        v-if="source === 'url'"
        v-model="url"
        label="Recipe web address"
        name="url"
        type="url"
        hint="Paste the address of a page with a recipe on it. Nothing is saved until you have reviewed it."
        autocomplete="off"
        required
        :error="error"
      />
      <AppFileInput
        v-else-if="source === 'file'"
        v-model="file"
        label="Recipe file"
        name="file"
        accept=".pdf,.docx,.jpg,.jpeg,.png,.heic,.heif"
        hint="Choose a PDF, a Word .docx file or a photo, up to 10 MB. A scan or a photo is read by an AI model, and the file is sent to it. Nothing is saved until you have reviewed it."
        :error="error"
      />
      <AppTextarea
        v-else
        v-model="text"
        label="Recipe text"
        name="text"
        :rows="12"
        hint="Paste the recipe with its title, an Ingredients heading and a Method heading. Nothing is saved until you have reviewed it."
        :error="error"
      />
      <div class="flex flex-wrap gap-3">
        <AppButton type="submit" :label="source === 'file' ? 'Import file' : 'Import recipe'" :loading="working" />
        <AppButton variant="quiet" label="Cancel" to="/recipes" />
      </div>
    </form>
    <ImportQueue />
  </div>
</template>
