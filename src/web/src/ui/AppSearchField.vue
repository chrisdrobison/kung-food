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
  }>(),
  { clearLabel: 'Clear the search box' },
)

const emit = defineEmits<{ clear: []; submit: [] }>()
</script>

<template>
  <UFormField :label="label">
    <UInput
      v-model="model"
      type="search"
      icon="lucide:search"
      autocomplete="off"
      enterkeyhint="search"
      :name="name"
      :maxlength="maxlength"
      :data-testid="dataTestid"
      size="xl"
      class="w-full"
      :ui="{ base: 'min-h-11 [&::-webkit-search-cancel-button]:hidden' }"
      @keydown.enter.prevent="emit('submit')"
    >
      <template v-if="model" #trailing>
        <UButton
          color="neutral"
          variant="link"
          icon="lucide:x"
          class="min-h-11 min-w-11 justify-center"
          :aria-label="clearLabel"
          @click="emit('clear')"
        />
      </template>
    </UInput>
  </UFormField>
</template>
