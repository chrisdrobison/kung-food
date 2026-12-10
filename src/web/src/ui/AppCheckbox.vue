<script setup lang="ts">
import UCheckbox from '@nuxt/ui/components/Checkbox.vue'

const model = defineModel<boolean>({ default: false })

defineProps<{ label: string; error?: string; describedby?: string }>()
</script>

<template>
  <div class="space-y-1">
    <UCheckbox v-model="model" :label="label" size="xl" :aria-describedby="describedby" :ui="{ root: 'min-h-11 items-center' }">
      <template v-if="$slots.label" #label><slot name="label" /></template>
    </UCheckbox>
    <p v-if="error" :id="describedby" role="alert" class="font-medium text-ink">{{ error }}</p>
  </div>
</template>
