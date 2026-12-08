<script setup lang="ts">
import UFormField from '@nuxt/ui/components/FormField.vue'
import UTextarea from '@nuxt/ui/components/Textarea.vue'

const model = defineModel<string>({ default: '' })

withDefaults(
  defineProps<{
    label: string
    hint?: string
    error?: string
    name?: string
    rows?: number
    disabled?: boolean
  }>(),
  { rows: 3 },
)
</script>

<template>
  <UFormField :label="label" :hint="hint" :error="error">
    <UTextarea v-model="model" :name="name" :rows="rows" :disabled="disabled" size="xl" class="w-full" />
  </UFormField>
</template>
