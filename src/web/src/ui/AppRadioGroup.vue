<script setup lang="ts">
import URadioGroup from '@nuxt/ui/components/RadioGroup.vue'

const model = defineModel<string>()

defineProps<{ label: string; options: { label: string; value: string; description?: string }[] }>()
</script>

<template>
  <URadioGroup
    v-model="model"
    :items="options"
    :aria-label="label"
    orientation="vertical"
    variant="card"
    size="md"
    :ui="{ item: 'kf-focus-host min-h-(--kf-target) items-center has-data-[state=checked]:border-(--kf-link)', indicator: 'bg-(--kf-link)', label: 'cursor-pointer text-ink break-words' }"
  />
</template>
