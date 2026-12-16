<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'

const model = defineModel<string>({ default: '' })

defineProps<{
  label: string
  submitLabel: 'Save' | 'Add'
  error?: string
  working?: boolean
  disabled?: boolean
  inputAttrs?: Record<string, string>
  submitAttrs?: Record<string, string>
  cancelAttrs?: Record<string, string>
}>()

const emit = defineEmits<{ submit: []; cancel: [] }>()
</script>

<template>
  <form class="flex flex-wrap items-start gap-2 py-1" novalidate @submit.prevent="emit('submit')" @keydown.esc.prevent="emit('cancel')">
    <AppField
      v-model="model"
      class="min-w-0 flex-1 basis-48"
      :label="label"
      hide-label
      autocomplete="off"
      :error="error"
      :input-attrs="inputAttrs"
    />
    <AppButton type="submit" :label="submitLabel" :loading="working" :disabled="disabled" v-bind="submitAttrs" />
    <AppButton variant="secondary" label="Cancel" :disabled="working" v-bind="cancelAttrs" @click="emit('cancel')" />
  </form>
</template>
