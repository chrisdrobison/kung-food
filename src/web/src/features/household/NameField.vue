<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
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
let refused: string | null = null
let gone = false

watch(
  () => props.value,
  (value) => {
    if (!typed) draft.value = value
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
  const outcome = await props.save(name)
  if (sending === name) sending = null
  if (typeof outcome === 'string') {
    refused = name
    typed = true
    if (gone) toast.fail(outcome)
    else error.value = outcome
  } else if (outcome === false && !typed) draft.value = props.value
}

/** Puts the saved name back; a panel around the field stays open. */
function revert(event: KeyboardEvent) {
  if (draft.value === props.value) return
  event.preventDefault()
  event.stopPropagation()
  draft.value = props.value
  typed = false
  refused = null
  error.value = undefined
}

onBeforeUnmount(() => {
  gone = true
  void commit()
})
</script>

<template>
  <div @focusout="commit" @keydown.enter.prevent="commit" @keydown.esc="revert">
    <AppField :model-value="draft" :label="label" :error="error" :disabled="disabled" autocomplete="off" :input-attrs="inputAttrs" @update:model-value="type" />
  </div>
</template>
