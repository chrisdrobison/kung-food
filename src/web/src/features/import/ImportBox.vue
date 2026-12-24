<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, useId, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ApiProblem, type DrivePickerSettings } from '@/api'
import TakePhotoButton from '@/features/photo-edit/TakePhotoButton.vue'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { useMediaQuery } from '@/ui/useMediaQuery'
import ImportFilePreview from './ImportFilePreview.vue'
import ImportFromDrive from './ImportFromDrive.vue'
import { findModelNote, formatFileSize, readImportBox } from './importBox'
import { getFileRefusal, startFileImportOf, startImportOf, startTextImportOf, textMaxLength } from './importSource'

const text = defineModel<string>('text', { required: true })
const file = defineModel<File | null>('file', { required: true })

const props = defineProps<{
  drive: DrivePickerSettings | null
  /** What was shared to the app with its address: the words are offered while the box still holds the address. */
  shared: { address: string; words: string } | null
  /** Whether a panel on the page has the filled button, so the box's are drawn secondary. */
  secondary?: boolean
}>()
const emit = defineEmits<{ driveFileStarted: [] }>()

const announceAfterMs = 600
const accept = '.pdf,.docx,.jpg,.jpeg,.png,.heic,.heif,.paprikarecipes,.paprikarecipe'

const router = useRouter()
const root = ref<HTMLFormElement | null>(null)
const picker = ref<InstanceType<typeof AppFileInput> | null>(null)
const coarse = useMediaQuery('(pointer: coarse)')
const content = computed(() => readImportBox(text.value))
const state = computed(() => (file.value ? 'file' : content.value.kind))
const says = computed(() => {
  if (content.value.kind === 'link') return `A page on ${content.value.host}`
  if (content.value.kind === 'text') return content.value.lines === 1 ? 'Pasted text, 1 line' : `Pasted text, ${content.value.lines} lines`
  return ''
})
const modelNote = computed(() => (file.value ? findModelNote(file.value.name) : undefined))
const offersWords = computed(() => !!props.shared?.words && state.value === 'link' && text.value === props.shared.address)

const error = ref<string>()
const errorId = useId()
const alert = ref<string>()
useErrorToast(alert, 'The import was not started')
const working = ref(false)
const over = ref(false)

watch([text, file], () => (error.value = undefined), { flush: 'sync' })

const announcement = ref('')
let timer: ReturnType<typeof setTimeout> | undefined
watch(
  () => (file.value ? `${file.value.name} chosen` : says.value),
  (words) => {
    clearTimeout(timer)
    timer = setTimeout(() => (announcement.value = words), announceAfterMs)
  },
)
let left = false
onBeforeUnmount(() => {
  left = true
  clearTimeout(timer)
})

/** Puts focus on the field, or with a file in its place on the button that sends it. */
async function focusField() {
  await nextTick()
  root.value?.querySelector<HTMLElement>('textarea, [data-box-send]')?.focus()
}

async function emptyAndFocus() {
  file.value = null
  text.value = ''
  await focusField()
}

/** Makes the field ready for a paste: a file is put aside and an address emptied, and text already there is kept. */
async function prepareForPasting() {
  if (working.value) return
  file.value = null
  if (content.value.kind !== 'text') text.value = ''
  await focusField()
}

function openFilePicker() {
  if (!working.value) picker.value?.openPicker()
}

/** Takes a file chosen, photographed or dropped, and brings the button that sends it into view. */
function takeFile(chosen: File | null) {
  if (working.value) return
  file.value = chosen
  if (chosen) void focusField()
}

defineExpose({ focusField, prepareForPasting, openFilePicker })

function findRefusal() {
  if (file.value) return getFileRefusal(file.value)
  if (content.value.kind === 'notAddress') return 'This is not a web address.'
  return content.value.kind === 'text' && text.value.length > textMaxLength
    ? 'This text is longer than 100,000 characters. Paste a shorter one.'
    : undefined
}

const refusals = ['import-url-invalid', 'import-text-invalid', 'import-file-invalid', 'import-file-too-large']

function startWhatTheBoxHolds() {
  if (file.value) return startFileImportOf(file.value)
  return content.value.kind === 'link' ? startImportOf(content.value.address) : startTextImportOf(text.value)
}

async function submit() {
  if (working.value || state.value === 'empty') return
  alert.value = undefined
  error.value = findRefusal()
  if (error.value) return focusField()

  working.value = true
  try {
    const started = await startWhatTheBoxHolds()
    if (!left) await router.push({ name: 'import', params: { importId: started.id } })
  } catch (failure) {
    if (failure instanceof ApiProblem && refusals.some((slug) => failure.type === `urn:kungfood:problem:${slug}`)) {
      error.value = failure.detail ?? 'This cannot be imported.'
    } else {
      const reason = toFailure(failure)
      alert.value = reason.kind === 'unreachable' ? 'Importing needs a connection. Try again when you are back online.' : reason.message
    }
    void focusField()
  } finally {
    working.value = false
  }
}

/** Enter gets the recipe of one address; in text it is a new line. With Ctrl or Cmd it gets either. */
function submitOnEnter(event: KeyboardEvent) {
  if (event.isComposing) return
  const oneAddress = content.value.kind === 'link' || content.value.kind === 'notAddress'
  if (!event.ctrlKey && !event.metaKey && (!oneAddress || event.shiftKey)) return
  event.preventDefault()
  void submit()
}

const holdsFiles = (event: DragEvent) => !!event.dataTransfer?.types.includes('Files')

function markDropTarget(event: DragEvent) {
  if (!holdsFiles(event)) return
  event.preventDefault()
  over.value = !working.value
}

function unmarkDropTarget(event: DragEvent) {
  if (!root.value?.contains(event.relatedTarget as Node | null)) over.value = false
}

function takeDropped(event: DragEvent) {
  over.value = false
  if (!holdsFiles(event)) return
  event.preventDefault()
  if (working.value) return
  const dropped = [...event.dataTransfer!.files]
  if (dropped.length > 1) error.value = 'Drop one file at a time.'
  else if (dropped[0]) takeFile(dropped[0])
}

function useSharedWords() {
  text.value = props.shared!.words
  void focusField()
}
</script>

<template>
  <form
    ref="root"
    :class="['rounded-[1.125rem] bg-tint p-4 md:p-6', over ? 'ring-2 ring-primary' : '']"
    novalidate
    data-import-box
    :data-drop-over="over ? '' : undefined"
    @submit.prevent="submit"
    @dragenter="markDropTarget"
    @dragover="markDropTarget"
    @dragleave="unmarkDropTarget"
    @drop="takeDropped"
  >
    <p class="sr-only" role="status" aria-live="polite" data-box-announcement>{{ announcement }}</p>

    <div v-if="!file" @keydown.enter="submitOnEnter">
      <AppTextarea
        v-model="text"
        label="Paste a link, or the whole recipe"
        hide-label
        placeholder="Paste a link, or the whole recipe"
        name="box"
        :rows="2"
        large
        :error="error"
        :readonly="working"
      />
    </div>
    <template v-else>
      <div class="flex flex-col items-start gap-2 rounded-xl border border-line bg-surface p-4" data-box-file>
        <p class="max-w-full font-semibold [overflow-wrap:anywhere]">{{ file.name }}</p>
        <p class="text-sm text-ink-muted">{{ formatFileSize(file.size) }}</p>
        <div :inert="working">
          <ImportFilePreview v-model:file="file" />
        </div>
      </div>
      <p v-if="modelNote" class="mt-2 text-sm text-ink-muted" data-import-scan-note>{{ modelNote }}</p>
      <p v-if="error" :id="errorId" role="alert" class="mt-2 font-medium text-error">{{ error }}</p>
    </template>

    <div
      class="flex flex-wrap items-center gap-2.5"
      :class="state === 'empty' ? 'mt-3.5' : 'has-[[data-drive-message]]:mt-3.5 has-[[data-drive-run]]:mt-3.5'"
    >
      <div v-show="state === 'empty'" class="contents">
        <TakePhotoButton :model-value="file" @update:model-value="takeFile" class="basis-full" icon="lucide:camera" :filled="!secondary" in-row stretch />
        <AppFileInput
          ref="picker"
          :model-value="file"
          @update:model-value="takeFile"
          :class="coarse ? 'flex-1' : ''"
          :label="coarse ? 'Choose a file' : 'Choose a file or photo'"
          name="file"
          :accept="accept"
          icon="lucide:file-text"
          :stretch="coarse"
          compact
          in-row
        />
      </div>
      <ImportFromDrive
        v-if="drive"
        :settings="drive"
        :label="coarse ? 'Drive' : 'Google Drive'"
        :offered="state === 'empty'"
        :button-class="coarse ? 'flex-1' : ''"
        @started="router.push({ name: 'import', params: { importId: $event } })"
        @after-start="emit('driveFileStarted')"
      />
      <span v-if="!coarse" v-show="state === 'empty'" class="text-[0.9375rem] text-ink-muted" data-drop-hint>or drop one here</span>
    </div>

    <div v-if="state !== 'empty'" class="mt-3.5 flex flex-wrap items-center gap-x-3 gap-y-2">
      <p v-if="says" class="flex min-w-0 flex-1 items-center gap-2 font-semibold text-primary" data-box-says>
        <AppIcon :name="content.kind === 'link' ? 'lucide:link' : 'lucide:clipboard-paste'" class="size-5 shrink-0" aria-hidden="true" />
        <span class="min-w-0 [overflow-wrap:anywhere]">{{ says }}</span>
      </p>
      <span v-else class="flex-1" />
      <AppButton variant="quiet" label="Clear" :disabled="working" @click="file ? ((file = null), focusField()) : emptyAndFocus()" />
      <AppButton
        class="max-md:w-full"
        type="submit"
        :variant="secondary ? 'secondary' : 'primary'"
        label="Get the recipe"
        :loading="working"
        :aria-describedby="file && error ? errorId : undefined"
        data-box-send
      />
    </div>
    <AppButton v-if="offersWords" class="mt-1" variant="quiet" label="Use the shared text instead" :disabled="working" @click="useSharedWords" />
  </form>
</template>
