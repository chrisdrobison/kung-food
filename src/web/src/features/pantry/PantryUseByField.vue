<script setup lang="ts">
import { onBeforeUnmount, ref, useTemplateRef, watch } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'

const props = defineProps<{
  useBy: string | null
  offline: boolean
  /** Saves the date and says whether it was kept. */
  save: (useBy: string | null) => Promise<boolean>
}>()

const first = '2000-01-01'
const last = '2100-12-31'
const sendAfter = 600

const root = useTemplateRef<HTMLElement>('root')
const draft = ref(props.useBy ?? '')
let typed = false
let timer: ReturnType<typeof setTimeout> | undefined

const isAllowed = (date: string) => date >= first && date <= last

watch(
  () => props.useBy,
  (useBy) => {
    if (!typed) draft.value = useBy ?? ''
  },
)

async function send(useBy: string | null) {
  typed = false
  if (useBy === props.useBy) return
  if (!(await props.save(useBy)) && !typed) draft.value = props.useBy ?? ''
}

function type(value: string) {
  draft.value = value
  typed = true
  clearTimeout(timer)
  if (value && isAllowed(value)) timer = setTimeout(() => void send(value), sendAfter)
}

/** Saves on Enter and on leaving the field. An empty field clears the date only when nothing half typed stands in it. */
function finish() {
  clearTimeout(timer)
  if (!typed) return
  if (draft.value) {
    if (isAllowed(draft.value)) void send(draft.value)
  } else if (!root.value?.querySelector('input')?.validity.badInput) void send(null)
}

function clear() {
  clearTimeout(timer)
  draft.value = ''
  void send(null)
}

onBeforeUnmount(finish)
</script>

<template>
  <div ref="root" class="flex items-end gap-2" data-pantry-use-by-form>
    <div class="min-w-0 flex-1" @focusout="finish" @keydown.enter.prevent="finish">
      <AppField :model-value="draft" label="Use by" type="date" :min="first" :max="last" name="pantry-use-by" :disabled="offline" @update:model-value="type" />
    </div>
    <AppButton v-if="useBy" variant="quiet" label="Clear" :disabled="offline" data-pantry-use-by-clear @click="clear" />
  </div>
</template>
