<script setup lang="ts">
import URadioGroup from '@nuxt/ui/components/RadioGroup.vue'

const model = defineModel<string>()

defineProps<{
  label: string
  options: { label: string; value: string }[]
  large?: boolean
}>()
</script>

<template>
  <URadioGroup
    v-model="model"
    :items="options"
    :aria-label="label"
    orientation="horizontal"
    variant="table"
    indicator="hidden"
    :size="large ? 'xl' : 'md'"
    :ui="{
      item: `kf-focus-host group ${large ? 'min-h-14' : 'min-h-11'} min-w-11 flex-1 items-center justify-center border-line-strong has-data-[state=checked]:bg-primary has-data-[state=checked]:border-primary`,
      label: 'cursor-pointer group-has-data-[state=checked]:text-inverted',
    }"
  />
</template>
