<script setup lang="ts">
import { useId } from 'vue'
import AppIcon from './AppIcon.vue'

/** A choice of one colour, each named in words; the chosen one has a tick and a ring. */
const model = defineModel<string>()

defineProps<{
  label: string
  /** `fill` and `ink` are CSS colour values, the ink for the tick on the fill. */
  options: { label: string; value: string; fill: string; ink: string }[]
}>()

const name = useId()
</script>

<template>
  <fieldset>
    <legend class="pb-1.5 text-sm font-medium text-ink">{{ label }}</legend>
    <div class="grid grid-cols-3 gap-2">
      <label v-for="option in options" :key="option.value" class="kf-focus-host relative flex min-h-(--kf-target) cursor-pointer flex-col items-center gap-1 rounded-[10px] p-1">
        <input v-model="model" type="radio" class="absolute inset-0 cursor-pointer opacity-0" :name="name" :value="option.value" />
        <span
          class="flex size-11 items-center justify-center rounded-full border border-line-strong"
          :class="model === option.value ? 'ring-2 ring-ink ring-offset-2 ring-offset-surface' : ''"
          :style="{ backgroundColor: option.fill, color: option.ink }"
          aria-hidden="true"
        >
          <AppIcon v-if="model === option.value" name="lucide:check" class="size-6" />
        </span>
        <span class="text-sm text-ink" :class="model === option.value ? 'font-semibold' : ''">{{ option.label }}</span>
      </label>
    </div>
  </fieldset>
</template>
