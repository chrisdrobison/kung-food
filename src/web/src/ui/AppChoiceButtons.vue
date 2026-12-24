<script setup lang="ts">
import { computed, useTemplateRef } from 'vue'
import AppIcon from './AppIcon.vue'
import type { AppIconName } from './icons'

const model = defineModel<string>()

const props = defineProps<{
  label: string
  options: { label: string; value: string; icon?: AppIconName; disabled?: boolean }[]
  disabled?: boolean
  /** One row for each choice with a round mark and a line between, for a list of names. */
  rows?: boolean
}>()

const group = useTemplateRef<HTMLElement>('group')
const enabled = computed(() => (props.disabled ? [] : props.options.filter((option) => !option.disabled)))
/** The one button Tab stops at. */
const stop = computed(() => (enabled.value.find((option) => option.value === model.value) ?? enabled.value[0])?.value)

const steps: Record<string, number> = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }

/** Arrows only move the focus: choosing saves a change, so it takes a press. */
function moveFocus(event: KeyboardEvent) {
  const step = steps[event.key]
  if (!step) return
  event.preventDefault()
  const buttons = [...group.value!.querySelectorAll<HTMLButtonElement>('button:not(:disabled)')]
  const at = buttons.indexOf(event.currentTarget as HTMLButtonElement)
  buttons[(at + step + buttons.length) % buttons.length]?.focus()
}
</script>

<template>
  <div ref="group" role="radiogroup" :aria-label="label" :class="rows ? 'flex flex-col border-t border-line' : 'flex flex-wrap gap-1.5'">
    <button
      v-for="option in options"
      :key="option.value"
      type="button"
      role="radio"
      :aria-checked="option.value === model"
      :tabindex="option.value === stop ? 0 : -1"
      :disabled="disabled || option.disabled"
      :data-value="option.value"
      class="kf-hit inline-flex min-w-0 items-center [overflow-wrap:anywhere] disabled:opacity-50"
      :class="
        rows
          ? 'min-h-[3.0625rem] gap-3 border-b border-line py-2 text-left text-[1.0625rem] text-ink hover:bg-tint'
          : [
              'min-h-[2.875rem] flex-[1_1_6rem] justify-center gap-1.5 rounded-[10px] border px-2 py-1 text-[0.9375rem] font-semibold',
              option.value === model ? 'border-primary bg-primary text-inverted' : 'border-edge bg-surface text-ink hover:bg-tint',
            ]
      "
      @click="option.value !== model && (model = option.value)"
      @keydown="moveFocus"
    >
      <span
        v-if="rows"
        aria-hidden="true"
        class="flex size-5.5 shrink-0 items-center justify-center rounded-full border"
        :class="option.value === model ? 'border-(--kf-link)' : 'border-line-strong'"
      >
        <span v-if="option.value === model" class="size-3 rounded-full bg-(--kf-link)" />
      </span>
      <AppIcon v-if="option.icon" :name="option.icon" class="size-4.5 shrink-0" aria-hidden="true" />
      {{ option.label }}
    </button>
  </div>
</template>
