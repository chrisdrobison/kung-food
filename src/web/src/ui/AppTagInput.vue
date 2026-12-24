<script setup lang="ts">
import { computed, nextTick, ref, useId, useTemplateRef, watch } from 'vue'
import UFormField from '@nuxt/ui/components/FormField.vue'
import UInput from '@nuxt/ui/components/Input.vue'
import AppIcon from './AppIcon.vue'

const query = defineModel<string>('query', { default: '' })

const props = defineProps<{
  label: string
  /** The labels already added, shown as chips with a remove button each. */
  tags: readonly string[]
  /** What can be picked for the typed text; empty when there is nothing to suggest. */
  suggestions: readonly string[]
  /** A quiet sentence about what the last change did, read out as a status. */
  notice?: string
  hint?: string
  error?: string
  name?: string
  maxlength?: number
  disabled?: boolean
  placeholder?: string
  /** A short field with only a line under it, named but with no label drawn. */
  underline?: boolean
}>()

const emit = defineEmits<{ submit: [text: string]; pick: [label: string]; remove: [label: string]; announce: [message: string] }>()

const field = useTemplateRef<{ inputRef: HTMLInputElement | null }>('field')
const listId = useId()
const active = ref(-1)
const dismissed = ref(false)

const open = computed(() => !dismissed.value && props.suggestions.length > 0)
const buildOptionId = (at: number) => `${listId}-${at}`
const count = computed(() => (open.value ? `${props.suggestions.length} to pick. Use the up and down arrows and Enter.` : ''))

watch(count, (message) => {
  if (message) emit('announce', message)
})

watch(
  () => props.suggestions,
  () => {
    active.value = -1
    dismissed.value = false
  },
)

function onInput(event: Event) {
  // A comma ends a tag, whether typed or pasted inside a list of them.
  const text = (event.target as HTMLInputElement).value
  if (text.includes(',')) emit('submit', text)
}

function pick(label: string) {
  emit('pick', label)
  active.value = -1
}

function onKeydown(event: KeyboardEvent) {
  if (event.isComposing || event.altKey || event.ctrlKey || event.metaKey) return
  const total = props.suggestions.length
  if ((event.key === 'ArrowDown' || event.key === 'ArrowUp') && open.value) {
    event.preventDefault()
    const step = event.key === 'ArrowDown' ? 1 : -1
    active.value = active.value < 0 ? (step > 0 ? 0 : total - 1) : (active.value + step + total) % total
  } else if (event.key === 'Enter') {
    if (open.value && active.value >= 0) {
      event.preventDefault()
      pick(props.suggestions[active.value]!)
    } else if (query.value.trim()) {
      event.preventDefault()
      emit('submit', query.value)
    }
  } else if (event.key === 'Escape' && open.value) {
    event.preventDefault()
    event.stopPropagation()
    dismissed.value = true
    active.value = -1
  }
}

async function remove(label: string) {
  emit('remove', label)
  await nextTick()
  field.value?.inputRef?.focus()
}
</script>

<template>
  <UFormField :label="label" :hint="hint" :error="error" :ui="{ label: underline ? 'sr-only' : 'block flex-1 pb-1', container: 'mt-0' }">
    <div class="flex flex-wrap items-center gap-2 pointer-coarse:gap-3">
      <ul v-if="tags.length > 0" class="contents" data-tag-chips>
        <li
          v-for="tag in tags"
          :key="tag"
          data-tag-chip
          class="flex min-h-(--kf-chip) items-center gap-1 rounded-full pr-0.5 pl-3 text-ink ring-1"
          :class="underline ? 'text-sm font-semibold ring-line-strong' : 'bg-sunken ring-line'"
        >
          <span class="break-all">{{ tag }}</span>
          <button
            type="button"
            class="kf-focus-host kf-hit flex min-h-(--kf-chip) min-w-(--kf-chip) items-center justify-center rounded-full"
            :aria-label="`Remove tag ${tag}`"
            :disabled="disabled"
            @click="remove(tag)"
          >
            <AppIcon name="lucide:x" aria-hidden="true" />
          </button>
        </li>
      </ul>
      <UInput
        ref="field"
        v-model="query"
        :name="name"
        :maxlength="maxlength"
        :disabled="disabled"
        autocomplete="off"
        enterkeyhint="done"
        :placeholder="placeholder"
        :variant="underline ? 'none' : 'outline'"
        size="md"
        :class="underline ? 'w-28' : 'min-w-40 flex-1'"
        :ui="{ base: underline ? 'min-h-11 rounded-none border-b border-line-strong px-0 text-(length:--kf-field-text) md:text-(length:--kf-field-text)' : 'min-h-[max(var(--kf-control),var(--kf-hit))] px-(--kf-px) text-(length:--kf-field-text) md:text-(length:--kf-field-text)' }"
        role="combobox"
        aria-autocomplete="list"
        :aria-expanded="open"
        :aria-controls="open ? listId : undefined"
        :aria-activedescendant="open && active >= 0 ? buildOptionId(active) : undefined"
        @input="onInput"
        @keydown="onKeydown"
        @focus="dismissed = false"
        @blur="dismissed = true"
      />
    </div>
    <ul
      v-if="open"
      :id="listId"
      role="listbox"
      :aria-label="`${label} suggestions`"
      class="mt-1 max-h-56 overflow-auto rounded-md border border-line-strong bg-surface"
      data-tag-suggestions
    >
      <li
        v-for="(suggestion, at) in suggestions"
        :id="buildOptionId(at)"
        :key="suggestion"
        role="option"
        :aria-selected="at === active"
        data-tag-suggestion
        class="flex min-h-(--kf-target) cursor-pointer items-center px-3 py-2 text-base"
        :class="at === active ? 'bg-sunken' : ''"
        @mousedown.prevent
        @click="pick(suggestion)"
      >
        {{ suggestion }}
      </li>
    </ul>
    <p v-if="notice" class="mt-1 text-sm text-ink-muted" data-tag-notice>{{ notice }}</p>
  </UFormField>
</template>
