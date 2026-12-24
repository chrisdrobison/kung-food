<script setup lang="ts">
import URadioGroup from '@nuxt/ui/components/RadioGroup.vue'

const model = defineModel<string>()

defineProps<{
  label: string
  options: { label: string; value: string }[]
  large?: boolean
  /** Keeps each label on one line, for a control that has room. */
  nowrap?: boolean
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
      item: `kf-focus-host group ${large ? 'min-h-14 min-w-11 border-line-strong px-1.5' : 'kf-hit min-h-(--kf-control) min-w-(--kf-control) border-edge py-(--kf-py)'} flex-1 items-center justify-center has-data-[state=checked]:bg-primary has-data-[state=checked]:border-primary`,
      label: `cursor-pointer group-has-data-[state=checked]:text-inverted ${nowrap ? 'whitespace-nowrap' : ''}`,
    }"
  />
</template>
