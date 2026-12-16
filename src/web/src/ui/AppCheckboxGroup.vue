<script setup lang="ts">
import { computed } from 'vue'
import UCheckboxGroup from '@nuxt/ui/components/CheckboxGroup.vue'

export interface CheckboxOption {
  label: string
  value: string
  description?: string
  /** A choice that is always on and cannot be changed. */
  fixed?: boolean
  /** Attributes (such as test hooks) put on the option's visible label. */
  attrs?: Record<string, string>
}

const model = defineModel<string[]>({ default: () => [] })

const props = defineProps<{ label: string; options: CheckboxOption[]; disabled?: boolean }>()

const items = computed(() => props.options.map((option) => ({ label: option.label, value: option.value, description: option.description, disabled: option.fixed })))
</script>

<template>
  <UCheckboxGroup
    v-model="model"
    :items="items"
    :aria-label="label"
    :disabled="disabled"
    variant="card"
    size="md"
    :ui="{ item: 'kf-focus-host min-h-(--kf-target) items-start', base: 'size-(--kf-check)', icon: 'size-[calc(var(--kf-check)*0.9)]', label: 'cursor-pointer text-ink' }"
  >
    <template #label="{ item }">
      <span v-bind="options.find((option) => option.value === item.value)?.attrs">{{ item.label }}</span>
    </template>
  </UCheckboxGroup>
</template>
