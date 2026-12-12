<script setup lang="ts">
import UFormField from '@nuxt/ui/components/FormField.vue'
import UInput from '@nuxt/ui/components/Input.vue'

const model = defineModel<string>({ default: '' })

withDefaults(
  defineProps<{
    label: string
    hint?: string
    error?: string
    required?: boolean
    type?: 'text' | 'email' | 'password' | 'number' | 'search' | 'tel' | 'url' | 'date'
    disabled?: boolean
    readonly?: boolean
    autocomplete?: string
    name?: string
    dataTestid?: string
    compact?: boolean
    min?: number | string
    max?: number | string
    step?: number
    inputmode?: 'numeric' | 'decimal'
    inputAttrs?: Record<string, string>
  }>(),
  { type: 'text' },
)
</script>

<template>
  <UFormField :label="label" :hint="hint" :error="error" :required="required">
    <UInput
      v-model="model"
      :type="type"
      :required="required"
      :disabled="disabled"
      :readonly="readonly"
      :autocomplete="autocomplete"
      :name="name"
      :data-testid="dataTestid"
      :min="min"
      :max="max"
      :step="step"
      :inputmode="inputmode"
      v-bind="inputAttrs"
      :size="compact ? 'md' : 'xl'"
      class="w-full"
      :ui="{ base: 'min-h-11' }"
    />
  </UFormField>
</template>
