<script setup lang="ts">
import URadioGroup from '@nuxt/ui/components/RadioGroup.vue'

export interface RadioOption {
  label: string
  value: string
  description?: string
  /** Attributes (such as test hooks) put on the option's visible label. */
  attrs?: Record<string, string>
}

const model = defineModel<string>()

defineProps<{ label: string; options: RadioOption[] }>()
</script>

<template>
  <URadioGroup
    v-model="model"
    :items="options"
    :aria-label="label"
    variant="card"
    size="lg"
    :ui="{ item: 'kf-focus-host min-h-11 items-start', label: 'cursor-pointer text-ink' }"
  >
    <template #label="{ item }">
      <span v-bind="(item as RadioOption).attrs">{{ item.label }}</span>
    </template>
  </URadioGroup>
</template>
