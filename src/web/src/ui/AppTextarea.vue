<script setup lang="ts">
import UFormField from '@nuxt/ui/components/FormField.vue'
import UTextarea from '@nuxt/ui/components/Textarea.vue'

const model = defineModel<string>({ default: '' })

withDefaults(
  defineProps<{
    label: string
    hideLabel?: boolean
    hint?: string
    error?: string
    placeholder?: string
    name?: string
    rows?: number
    disabled?: boolean
  }>(),
  { rows: 3 },
)
</script>

<template>
  <UFormField :label="label" :hint="hint" :error="error" :ui="{ label: hideLabel ? 'sr-only' : 'block flex-1 pb-1', container: 'mt-0' }">
    <UTextarea v-model="model" :name="name" :rows="rows" :placeholder="placeholder" :disabled="disabled" size="md" class="w-full" :ui="{ base: 'px-(--kf-px) py-(--kf-py) text-(length:--kf-field-text) md:text-(length:--kf-field-text)' }" />
  </UFormField>
</template>
