<script setup lang="ts">
import UButton from '@nuxt/ui/components/Button.vue'
import UFormField from '@nuxt/ui/components/FormField.vue'
import UInput from '@nuxt/ui/components/Input.vue'

const model = defineModel<string>({ default: '' })

withDefaults(
  defineProps<{
    label: string
    clearLabel?: string
    maxlength?: number
    name?: string
    dataTestid?: string
    placeholder?: string
    /** Keeps the label for a screen reader and draws only the placeholder. */
    hideLabel?: boolean
  }>(),
  { clearLabel: 'Clear the search box' },
)

const emit = defineEmits<{ clear: []; submit: [] }>()
</script>

<template>
  <UFormField :label="label" :ui="{ label: hideLabel ? 'sr-only' : 'block flex-1 pb-1', container: 'mt-0' }">
    <UInput
      v-model="model"
      type="search"
      icon="lucide:search"
      autocomplete="off"
      enterkeyhint="search"
      :name="name"
      :placeholder="placeholder"
      :maxlength="maxlength"
      :data-testid="dataTestid"
      size="md"
      class="w-full"
      :ui="{ base: [hideLabel ? 'min-h-[max(var(--kf-control),var(--kf-hit))]' : 'min-h-(--kf-control)', 'ps-9 pe-(--kf-px) text-(length:--kf-field-text) md:text-(length:--kf-field-text) [&::-webkit-search-cancel-button]:hidden'] }"
      @keydown.enter.prevent="emit('submit')"
    >
      <template v-if="model" #trailing>
        <UButton
          color="neutral"
          variant="link"
          icon="lucide:x"
          size="md"
          class="kf-hit min-h-(--kf-control-sm) min-w-(--kf-control-sm) justify-center"
          :aria-label="clearLabel"
          @click="emit('clear')"
        />
      </template>
    </UInput>
  </UFormField>
</template>
