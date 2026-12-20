<script setup lang="ts">
import { useId } from 'vue'

const model = defineModel<string>({ default: '' })

defineProps<{
  label: string
  /** Keeps the label as the select's name but draws no text; for a select in a row whose place says what it is. */
  hideLabel?: boolean
  options: { label: string; value: string; disabled?: boolean }[]
  error?: string
  name?: string
  disabled?: boolean
}>()

const id = useId()
</script>

<template>
  <div class="flex flex-col">
    <label :for="id" :class="hideLabel ? 'sr-only' : 'block pb-1.5 text-sm font-medium text-ink'">{{ label }}</label>
    <select
      :id="id"
      v-model="model"
      :name="name"
      :disabled="disabled"
      :aria-invalid="error ? 'true' : undefined"
      :aria-describedby="error ? `${id}-error` : undefined"
      :class="hideLabel ? 'min-h-[max(var(--kf-control),var(--kf-hit))]' : 'min-h-(--kf-control)'"
      class="w-full rounded-md border border-line-strong bg-surface px-2 text-(length:--kf-field-text) text-ink"
    >
      <option v-for="option in options" :key="option.value" :value="option.value" :disabled="option.disabled">{{ option.label }}</option>
    </select>
    <p v-if="error" :id="`${id}-error`" class="pt-1.5 text-error">{{ error }}</p>
  </div>
</template>
