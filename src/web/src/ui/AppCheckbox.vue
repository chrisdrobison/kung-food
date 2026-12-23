<script setup lang="ts">
import UCheckbox from '@nuxt/ui/components/Checkbox.vue'

const model = defineModel<boolean>({ default: false })

defineProps<{ label: string; error?: string; describedby?: string; stretch?: boolean; disabled?: boolean }>()
</script>

<template>
  <div class="space-y-1">
    <UCheckbox v-model="model" :label="label" size="md" :disabled="disabled" :aria-describedby="describedby" :ui="{ root: ['min-h-(--kf-target) items-center', stretch ? 'static' : ''], base: 'size-(--kf-check)', icon: 'size-[calc(var(--kf-check)*0.9)]', container: 'relative z-10 h-auto', wrapper: 'min-w-0 text-(length:--kf-control-text)', label: 'after:absolute after:inset-0' }">
      <template v-if="$slots.label" #label><slot name="label" /></template>
    </UCheckbox>
    <p v-if="error" :id="describedby" role="alert" class="font-medium text-ink">{{ error }}</p>
  </div>
</template>
