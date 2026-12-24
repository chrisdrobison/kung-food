<script setup lang="ts" generic="T">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useId, useSlots, useTemplateRef, watch } from 'vue'
import UButton from '@nuxt/ui/components/Button.vue'
import UFormField from '@nuxt/ui/components/FormField.vue'
import UInput from '@nuxt/ui/components/Input.vue'
import type { AppIconName } from './icons'

const text = defineModel<string>({ default: '' })
/** Whether the list may show; Escape, focus leaving and a press outside set it false, typing and focus true. */
const open = defineModel<boolean>('open', { default: false })

const props = withDefaults(
  defineProps<{
    label: string
    options: readonly T[]
    optionKey: (option: T) => string
    /** The option active before an arrow is pressed, or -1 for none. */
    start?: number
    /** The options are for an earlier text: none is active and Enter submits. */
    stale?: boolean
    /** A sentence under the options, such as that there are none. */
    message?: string
    placeholder?: string
    hideLabel?: boolean
    maxlength?: number
    icon?: AppIconName
    clearLabel?: string
    /** The list takes the room left under the field instead of floating over the page. */
    inline?: boolean
  }>(),
  { start: -1, clearLabel: 'Clear the field', icon: 'lucide:search' },
)

const slots = useSlots()

const emit = defineEmits<{ pick: [option: T]; submit: []; focus: []; leave: []; escape: [] }>()

const root = useTemplateRef<HTMLElement>('root')
const field = useTemplateRef<{ inputRef: HTMLInputElement | null }>('field')
const listId = useId()
const active = ref(-1)

const shown = computed(() => open.value && (props.options.length > 0 || !!props.message))
const listed = computed(() => shown.value && props.options.length > 0)
const buildOptionId = (at: number) => `${listId}-${at}`

watch(
  () => [props.options.map(props.optionKey).join('\n'), props.start, props.stale] as const,
  ([keys, start, stale], before) => {
    if (before && keys === before[0] && start === before[1] && stale === before[2]) return
    active.value = stale ? -1 : start
  },
  { immediate: true },
)

async function move(step: number) {
  const total = props.options.length
  if (props.stale || total === 0) return
  active.value = active.value < 0 ? (step > 0 ? 0 : total - 1) : (active.value + step + total) % total
  await nextTick()
  document.getElementById(buildOptionId(active.value))?.scrollIntoView?.({ block: 'nearest' })
}

function onKeydown(event: KeyboardEvent) {
  if (event.isComposing || event.altKey || event.ctrlKey || event.metaKey) return
  if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
    event.preventDefault()
    if (shown.value) void move(event.key === 'ArrowDown' ? 1 : -1)
    else open.value = true
  } else if (event.key === 'Enter') {
    event.preventDefault()
    if (!open.value && props.options.length > 0) open.value = true
    else if (!props.stale && shown.value && props.options[active.value] !== undefined) emit('pick', props.options[active.value]!)
    else emit('submit')
  } else if (event.key === 'Escape') {
    event.preventDefault()
    // With no options to put away, one press is enough to leave.
    const hadOptions = listed.value
    if (shown.value || (open.value && slots.top)) {
      event.stopPropagation()
      open.value = false
    }
    if (!hadOptions) emit('escape')
  }
}

function onInput() {
  open.value = true
}

let focusingQuietly = false

function onFocus() {
  if (!focusingQuietly) open.value = true
  emit('focus')
}

function onFocusout(event: FocusEvent) {
  // With nothing taking the focus (a press on blank space, a phone's keyboard closing) the list stays.
  const next = event.relatedTarget as Node | null
  if (!next || root.value?.contains(next)) return
  open.value = false
  emit('leave')
}

function onPressAnywhere(event: Event) {
  // An inline list covers the screen, so nothing is outside it.
  if (!props.inline && !root.value?.contains(event.target as Node)) open.value = false
}

onMounted(() => document.addEventListener('pointerdown', onPressAnywhere, true))
onBeforeUnmount(() => document.removeEventListener('pointerdown', onPressAnywhere, true))

/** Puts focus in the field. Quietly, it does not open the list. */
function focus(quietly = false) {
  focusingQuietly = quietly
  field.value?.inputRef?.focus()
  focusingQuietly = false
}

function clear() {
  text.value = ''
  focus()
}

defineExpose({ focus, blur: () => field.value?.inputRef?.blur() })
</script>

<template>
  <div ref="root" class="flex flex-col gap-2" :class="inline ? 'min-h-0 flex-1' : ''" @focusout="onFocusout">
    <slot name="before" />
    <div class="relative flex flex-col gap-2" :class="inline ? 'min-h-0 flex-1' : ''">
      <div class="flex items-center gap-2">
        <UFormField :label="label" class="min-w-0 flex-1" :ui="{ label: hideLabel ? 'sr-only' : 'block flex-1 pb-1', container: 'mt-0' }">
          <UInput
            ref="field"
            v-model="text"
            type="text"
            inputmode="search"
            :icon="icon"
            autocomplete="off"
            enterkeyhint="done"
            size="md"
            class="w-full"
            :placeholder="placeholder"
            :maxlength="maxlength"
            :ui="{ base: 'min-h-[max(var(--kf-control),var(--kf-hit))] ps-9 pe-10 text-(length:--kf-field-text) md:text-(length:--kf-field-text)' }"
            role="combobox"
            aria-autocomplete="list"
            :aria-expanded="listed"
            :aria-controls="listed ? listId : undefined"
            :aria-activedescendant="listed && active >= 0 ? buildOptionId(active) : undefined"
            @input="onInput"
            @keydown="onKeydown"
            @focus="onFocus"
            @click="onFocus"
          >
            <template v-if="text" #trailing>
              <UButton
                color="neutral"
                variant="link"
                icon="lucide:x"
                size="md"
                class="kf-hit min-h-(--kf-control-sm) min-w-(--kf-control-sm) justify-center"
                :aria-label="clearLabel"
                @mousedown.prevent
                @click="clear"
              />
            </template>
          </UInput>
        </UFormField>
        <slot name="trailing" />
      </div>
      <slot name="between" />
      <div
        v-if="shown || (open && $slots.top)"
        class="overflow-auto overscroll-contain"
        :class="inline ? 'min-h-0 flex-1' : 'absolute inset-x-0 top-full z-20 mt-1 max-h-96 rounded-md border border-line bg-surface shadow-lg'"
        data-combobox-panel
      >
        <div v-if="$slots.top" class="px-3 py-2">
          <slot name="top" />
        </div>
        <ul v-if="options.length > 0" :id="listId" role="listbox" :aria-label="label" class="divide-y divide-line">
          <li
            v-for="(option, at) in options"
            :id="buildOptionId(at)"
            :key="optionKey(option)"
            role="option"
            :aria-selected="at === active"
            class="flex min-h-(--kf-target) cursor-pointer items-center px-3 py-2 hover:bg-sunken"
            :class="at === active ? 'bg-sunken' : ''"
            @mousedown.prevent
            @click="emit('pick', option)"
          >
            <slot name="option" :option="option" />
          </li>
        </ul>
        <div v-if="message" class="px-3 py-2">
          <slot name="message">
            <p class="text-ink-muted">{{ message }}</p>
          </slot>
        </div>
      </div>
    </div>
  </div>
</template>
