<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref } from 'vue'
import { toFailure } from '@/features/recipe/recipeSource'
import AppField from '@/ui/AppField.vue'
import { useAppToast } from '@/ui/useAppToast'
import { getFailureMessage } from './cookbookSource'

/** A section's name that turns into a field where it stands. With no name it is the open field of a new section. */
const props = defineProps<{
  name?: string
  /** Saves the name; a refusal is thrown. */
  submit: (name: string) => Promise<unknown>
}>()
const emit = defineEmits<{ done: [saved: boolean, takeFocus: boolean] }>()

const root = ref<HTMLElement | null>(null)
const editing = ref(!props.name)
const draft = ref(props.name ?? '')
const problem = ref<string | undefined>()
const working = ref(false)

const toast = useAppToast()
let gone = false
onBeforeUnmount(() => (gone = true))

const findInput = () => root.value?.querySelector('input')

async function focusField() {
  await nextTick()
  findInput()?.focus()
  findInput()?.select()
}

function startEditing() {
  if (editing.value) return void focusField()
  draft.value = props.name ?? ''
  problem.value = undefined
  editing.value = true
  void focusField()
}

/** True while focus is still here, or has gone nowhere. */
function holdsFocus() {
  const active = document.activeElement
  return !active || active === document.body || !!root.value?.contains(active)
}

/** Closes the field, and after a key puts focus back on the name unless it was moved elsewhere. */
async function finish(saved: boolean, fromKeys: boolean) {
  const takeFocus = fromKeys && holdsFocus()
  editing.value = false
  problem.value = undefined
  emit('done', saved, takeFocus)
  if (!takeFocus) return
  await nextTick()
  root.value?.querySelector('button')?.focus()
}

let startAnother = false
/** The button last pressed for another section, which counts as still being here. */
let pressed: Element | null = null

const mayFocusField = () => holdsFocus() || (!!pressed && document.activeElement === pressed)

async function commit(fromKeys: boolean) {
  if (!editing.value || working.value) return
  const typed = draft.value.trim()
  if (!typed || typed === props.name) return finish(false, fromKeys)
  working.value = true
  problem.value = undefined
  try {
    await props.submit(typed)
    if (startAnother) {
      draft.value = ''
      if (mayFocusField()) await focusField()
    } else {
      // The member may have gone back into a field they left, which is about to close under them.
      const cameBack = !fromKeys && document.activeElement === findInput()
      await finish(true, fromKeys || cameBack)
    }
  } catch (error) {
    const reason = getFailureMessage(toFailure(error))
    problem.value = reason
    if (gone) toast.fail(`“${typed}” was not saved. ${reason}`)
    else if ((startAnother || fromKeys) && mayFocusField()) void focusField()
  } finally {
    startAnother = false
    working.value = false
  }
}

/** For the open field of a new section: saves what is typed, once, and leaves an empty field for the next one. */
async function saveAndStartAnother(button: Element) {
  pressed = button
  if (!draft.value.trim()) return focusField()
  startAnother = true
  await commit(false)
}

function handleEnter(event: KeyboardEvent) {
  if (event.isComposing) return
  event.preventDefault()
  void commit(true)
}

function handleEscape(event: KeyboardEvent) {
  event.preventDefault()
  event.stopPropagation()
  if (!working.value) void finish(false, true)
}

if (!props.name) void focusField()

defineExpose({ startEditing, saveAndStartAnother })
</script>

<template>
  <span ref="root" class="block min-w-0 flex-1" data-section-name-field>
    <AppField
      v-if="editing"
      v-model="draft"
      label="Section name"
      hide-label
      autocomplete="off"
      class="max-w-md"
      input-class="font-heading text-[1.375rem]! font-bold sm:text-[1.625rem]!"
      :error="problem"
      :readonly="working"
      @keydown.enter="handleEnter"
      @keydown.esc="handleEscape"
      @focusout="commit(false)"
    />
    <button v-else type="button" class="kf-hit max-w-full rounded-lg text-left [overflow-wrap:anywhere] hover:bg-tint" data-section-name-button @click="startEditing">
      {{ name }}
    </button>
  </span>
</template>
