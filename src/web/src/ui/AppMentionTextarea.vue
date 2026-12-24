<script setup lang="ts">
import { computed, nextTick, ref, useId, useTemplateRef, watch } from 'vue'
import UFormField from '@nuxt/ui/components/FormField.vue'
import UTextarea from '@nuxt/ui/components/Textarea.vue'
import { filterMentionOptions, findMentionAt, type Mention, type MentionOption } from './mention'

const model = defineModel<string>({ default: '' })

const props = withDefaults(
  defineProps<{
    label: string
    hideLabel?: boolean
    hint?: string
    error?: string
    name?: string
    rows?: number
    disabled?: boolean
    /** What can be picked after an @. A pick inserts the option's label in place of the @ and what follows it. */
    options: MentionOption[]
  }>(),
  { rows: 3 },
)

const emit = defineEmits<{ pick: [option: MentionOption, mention: Mention]; announce: [message: string] }>()

const field = useTemplateRef<{ textareaRef: HTMLTextAreaElement | null }>('field')
const listId = useId()
const mention = ref<Mention | null>(null)
const dismissedAt = ref<number | null>(null)
const active = ref(0)

const matches = computed(() => (mention.value ? filterMentionOptions(props.options, mention.value.query) : []))
const open = computed(() => matches.value.length > 0)
const buildOptionId = (at: number) => `${listId}-${at}`
const status = computed(() => (open.value ? `${matches.value.length} to pick. Use the up and down arrows and Enter.` : ''))

watch(status, (message) => {
  if (message) emit('announce', message)
})

watch(
  () => [mention.value?.start, mention.value?.query],
  () => {
    active.value = 0
  },
)

function track() {
  const element = field.value?.textareaRef
  if (!element) return
  const found = element.selectionStart === element.selectionEnd ? findMentionAt(element.value, element.selectionStart) : null
  if (!found) dismissedAt.value = null
  mention.value = found && found.start !== dismissedAt.value ? found : null
}

async function choose(option: MentionOption) {
  const chosen = mention.value
  if (!chosen) return
  mention.value = null
  emit('pick', option, chosen)
  await nextTick()
  const element = field.value?.textareaRef
  const caret = chosen.start + option.label.length
  element?.focus()
  element?.setSelectionRange(caret, caret)
}

function onKeydown(event: KeyboardEvent) {
  if (!open.value || event.isComposing || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return
  const count = matches.value.length
  if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
    event.preventDefault()
    active.value = (active.value + (event.key === 'ArrowDown' ? 1 : count - 1)) % count
  } else if (event.key === 'Enter') {
    event.preventDefault()
    void choose(matches.value[active.value]!)
  } else if (event.key === 'Escape') {
    event.preventDefault()
    event.stopPropagation()
    dismissedAt.value = mention.value!.start
    mention.value = null
  }
}
</script>

<template>
  <UFormField :label="label" :hint="hint" :error="error" :ui="{ label: hideLabel ? 'sr-only' : 'block flex-1 pb-1', container: 'mt-0' }">
    <UTextarea
      ref="field"
      v-model="model"
      :name="name"
      :rows="rows"
      autoresize
      :disabled="disabled"
      size="md"
      class="w-full"
      :ui="{ base: 'px-(--kf-px) py-(--kf-py) text-(length:--kf-field-text) md:text-(length:--kf-field-text)' }"
      role="combobox"
      aria-autocomplete="list"
      :aria-expanded="open"
      :aria-controls="open ? listId : undefined"
      :aria-activedescendant="open ? buildOptionId(active) : undefined"
      @input="track"
      @click="track"
      @keyup="track"
      @keydown="onKeydown"
      @blur="mention = null"
    />
    <ul
      v-if="open"
      :id="listId"
      role="listbox"
      :aria-label="`${label}: ingredients to link`"
      class="mt-1 max-h-56 overflow-auto rounded-md border border-line-strong bg-surface"
    >
      <li
        v-for="(option, at) in matches"
        :id="buildOptionId(at)"
        :key="option.id"
        role="option"
        :aria-selected="at === active"
        class="min-h-(--kf-target) cursor-pointer px-3 py-2 text-base"
        :class="at === active ? 'bg-sunken' : ''"
        @mousedown.prevent
        @click="choose(option)"
      >
        <span class="font-medium">{{ option.label }}</span>
        <span v-if="option.detail !== option.label" class="block text-sm text-ink-muted">{{ option.detail }}</span>
      </li>
    </ul>
  </UFormField>
</template>
