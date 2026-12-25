<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, watch } from 'vue'
import AppField from '@/ui/AppField.vue'
import { useAppToast } from '@/ui/useAppToast'

const props = defineProps<{
  value: string
  label: string
  disabled?: boolean
  inputAttrs?: Record<string, string>
  /** What is wrong with a name, or null when it can be sent. */
  refuse: (name: string) => string | null
  /** Saves the name: null when kept, the words to show at the field when refused, false when it failed otherwise. */
  save: (name: string) => Promise<string | null | false>
}>()

const toast = useAppToast()
const draft = ref(props.value)
const error = ref<string>()
let typed = false
let sending: string | null = null
let waiting = 0
let refused: string | null = null
let gone = false

watch(
  () => props.value,
  (value) => {
    if (!typed && !waiting) draft.value = value
  },
)

function type(value: string) {
  draft.value = value
  typed = true
  error.value = undefined
}

/** Saves a changed name once, however many of Enter, leaving and closing ask for it. */
async function commit() {
  if (props.disabled) return
  const name = draft.value.trim()
  if (name === (sending ?? props.value) || name === refused) return
  const refusal = props.refuse(name)
  if (refusal) {
    error.value = refusal
    return
  }
  sending = name
  typed = false
  waiting++
  const outcome = await props.save(name)
  if (--waiting === 0) sending = null
  if (outcome === null) refused = null
  if (typeof outcome === 'string') showRefusal(name, outcome)
  await nextTick()
  if (!typed && !waiting) draft.value = props.value
}

/** Shows a refusal at the field, or as a toast when the field is gone or holds a newer name. */
function showRefusal(name: string, words: string) {
  if (gone || typed || waiting) return toast.fail(words)
  refused = name
  typed = true
  error.value = words
}

/** Saves on Enter, unless that Enter only confirmed what an input method composed. */
function commitOnEnter(event: KeyboardEvent) {
  if (event.isComposing) return
  event.preventDefault()
  void commit()
}

/** Puts back the saved name, or the one being saved; a panel around the field stays open. */
function revert(event: KeyboardEvent) {
  const kept = sending ?? props.value
  if (draft.value === kept) return
  event.preventDefault()
  event.stopPropagation()
  draft.value = kept
  typed = false
  refused = null
  error.value = undefined
}

/** Whether a changed name that could be sent has not been. */
function isUnsent() {
  const name = draft.value.trim()
  return name !== (sending ?? props.value) && name !== refused && !props.refuse(name)
}

onBeforeUnmount(() => {
  gone = true
  if (props.disabled && isUnsent()) toast.fail('The new name was not saved. There is no connection.')
  else void commit()
})
</script>

<template>
  <div @focusout="commit" @keydown.enter="commitOnEnter" @keydown.esc="revert">
    <AppField :model-value="draft" :label="label" :error="error" :disabled="disabled" autocomplete="off" :input-attrs="inputAttrs" @update:model-value="type" />
  </div>
</template>
