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
    /** Grows with what is typed. */
    autoresize?: boolean
    /** The classes of a page's title, typed in place: large, with only a line under it. */
    titleClass?: string
    readonly?: boolean
    /** A page's one big box: larger type, growing with its text. */
    large?: boolean
  }>(),
  { rows: 3 },
)
</script>

<template>
  <UFormField :label="label" :hint="hint" :error="error" :ui="{ label: hideLabel ? 'sr-only' : 'block flex-1 pb-1', container: 'mt-0' }">
    <UTextarea
      v-model="model"
      :name="name"
      :rows="rows"
      :placeholder="placeholder"
      :disabled="disabled"
      :readonly="readonly"
      :autoresize="autoresize || large"
      :maxrows="large ? 10 : undefined"
      :variant="titleClass ? 'none' : 'outline'"
      size="md"
      class="w-full"
      :ui="{ base: titleClass ? ['resize-none overflow-hidden rounded-none border-b border-line-strong px-0 py-1 font-heading leading-[1.04] font-extrabold', titleClass] : large ? 'max-h-80 rounded-xl px-4 py-3.5 text-lg md:text-xl' : ['px-(--kf-px) py-(--kf-py) text-(length:--kf-field-text) md:text-(length:--kf-field-text)', autoresize ? 'resize-none' : ''] }"
    />
  </UFormField>
</template>
