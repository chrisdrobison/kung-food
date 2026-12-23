<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiProblem, type DrivePickerSettings } from '@/api'
import { focusFirstError } from '@/features/session/focusFirstError'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import TakePhotoButton from '@/features/photo-edit/TakePhotoButton.vue'
import ImportBookmark from './ImportBookmark.vue'
import ImportFromDrive from './ImportFromDrive.vue'
import ImportFilePreview from './ImportFilePreview.vue'
import ImportQueue from './ImportQueue.vue'
import { parseSharedImport } from './sharedImport'
import { getFileRefusal, loadDriveSettings, startFileImportOf, startImportOf, startTextImportOf, textMaxLength } from './importSource'

const readSingleQueryValue = (value: unknown) => (typeof value === 'string' ? value : undefined)
const router = useRouter()
const route = useRoute()
const form = ref<HTMLElement | null>(null)
const source = ref(
  route.query.source === 'text' ? 'text' : route.query.source === 'file' ? 'file' : route.query.source === 'drive' ? 'drive' : 'url',
)
const drive = ref<DrivePickerSettings | null>(null)
const queue = ref<{ refresh: () => Promise<void> } | null>(null)
const url = ref('')
const text = ref('')
const file = ref<File | null>(null)
const taken = ref<File | null>(null)
const error = ref<string>()
const alert = ref<string>()
useErrorToast(alert, 'The import was not started')
const working = ref(false)

const shared = parseSharedImport({ title: readSingleQueryValue(route.query.title), text: readSingleQueryValue(route.query.text), url: readSingleQueryValue(route.query.url) })
if (shared) {
  source.value = shared.source
  if (shared.source === 'url') url.value = shared.url
  text.value = shared.text
}
if (['title', 'text', 'url'].some((key) => key in route.query)) void router.replace({ name: 'import-start', query: {} })

watch(taken, (photo) => {
  if (!photo) return
  file.value = photo
  taken.value = null
})

watch(
  [file, source],
  () => {
    error.value = undefined
  },
  { flush: 'sync' },
)

const sources = computed(() => [
  { label: 'Web address', value: 'url' },
  { label: 'Pasted text', value: 'text' },
  { label: 'File', value: 'file' },
  ...(drive.value ? [{ label: 'Google Drive', value: 'drive' }] : []),
])

onMounted(async () => {
  drive.value = await loadDriveSettings()
  if (!drive.value && source.value === 'drive') source.value = 'url'
})

const openStartedDriveImport = (importId: string) => router.push({ name: 'import', params: { importId } })

function getRefusal() {
  if (source.value === 'url') return url.value.trim() === '' ? 'Paste the address of a recipe page.' : undefined
  if (source.value === 'file') return getFileRefusal(file.value)
  if (text.value.trim() === '') return 'Paste the text of a recipe.'
  return text.value.length > textMaxLength ? 'This text is longer than 100,000 characters. Paste a shorter one.' : undefined
}

async function submit() {
  error.value = undefined
  alert.value = undefined
  error.value = getRefusal()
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
      const reason = toFailure(failure)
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
    <div class="flex items-center gap-1">
      <h1 data-page-heading tabindex="-1" class="text-title font-semibold">Import a recipe</h1>
      <AppInfo label="About importing a recipe" data-import-about>
        <p>Bring in a recipe from a web page, pasted text or a file instead of typing it in.</p>
        <p data-import-review-first>Nothing is saved until you have reviewed it.</p>
        <p v-if="source === 'file'" data-import-formats>
          Choose a PDF, a Word .docx file or a photo, up to 10 MB, or recipes exported from the Paprika app (.paprikarecipes), up to 50 MB.
        </p>
        <p v-else-if="source === 'text'" data-import-headings>Put a line that says Ingredients above the ingredients and one that says Instructions above the steps, so Kung Food can tell them apart.</p>
      </AppInfo>
    </div>
    <form ref="form" class="mt-4 max-w-3xl space-y-4" novalidate @submit.prevent="submit">
      <AppSegmentedControl v-model="source" class="max-w-sm" label="What to import from" :options="sources" />
      <ImportFromDrive v-if="source === 'drive' && drive" :settings="drive" @started="openStartedDriveImport" @after-start="queue?.refresh()" />
      <div v-else-if="source === 'url' || source === 'file'" class="flex flex-col items-start gap-3 sm:flex-row">
        <AppField
          v-if="source === 'url'"
          v-model="url"
          class="w-full sm:min-w-0 sm:flex-1"
          label="Recipe web address"
          name="url"
          type="url"
          autocomplete="off"
          required
          :error="error"
        />
        <AppFileInput
          v-else
          v-model="file"
          class="w-full sm:min-w-0 sm:flex-1"
          label="Recipe file"
          name="file"
          accept=".pdf,.docx,.jpg,.jpeg,.png,.heic,.heif,.paprikarecipes,.paprikarecipe"
          :error="error"
        />
        <TakePhotoButton v-if="source === 'file'" v-model="taken" class="-ml-(--kf-px) sm:mt-6.5" />
        <AppButton :class="source === 'file' ? 'sm:mt-6.5' : 'sm:mt-6'" type="submit" :label="source === 'file' ? 'Import file' : 'Import recipe'" :loading="working" />
      </div>
      <ImportFilePreview v-if="source === 'file'" v-model:file="file" />
      <template v-else-if="source === 'text'">
        <AppTextarea v-model="text" label="Recipe text" name="text" :rows="12" :error="error" />
        <AppButton type="submit" label="Import recipe" :loading="working" />
      </template>
      <p v-if="source === 'file'" class="text-sm text-ink-muted" data-import-scan-note>A scan or photo is sent to an AI model.</p>
    </form>
    <ImportQueue ref="queue" />
    <ImportBookmark />
  </div>
</template>
