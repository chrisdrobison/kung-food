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
    type?: 'text' | 'email' | 'password' | 'number' | 'search' | 'tel' | 'url'
    disabled?: boolean
    dataTestid?: string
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
      :data-testid="dataTestid"
      size="xl"
      class="w-full"
      :ui="{ base: 'min-h-11' }"
    />
  </UFormField>
</template>
