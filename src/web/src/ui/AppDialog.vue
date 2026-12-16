<script setup lang="ts">
import { computed } from 'vue'
import UModal from '@nuxt/ui/components/Modal.vue'

const open = defineModel<boolean>('open', { default: false })

const props = defineProps<{
  title: string
  description?: string
  /** Where focus goes when the dialog closes, instead of back to what opened it; return nothing to use the default. */
  focusAfterClose?: () => HTMLElement | null | undefined
}>()

const content = computed(() => ({
  onCloseAutoFocus: (event: Event) => {
    const target = props.focusAfterClose?.()
    if (!target) return
    event.preventDefault()
    target.focus()
  },
}))
</script>

<template>
  <UModal v-model:open="open" :title="title" :description="description" :close="false" :content="content" :ui="{ content: 'max-w-md' }">
    <template #body>
      <slot />
    </template>
    <template #footer>
      <div class="flex w-full flex-wrap justify-end gap-2">
        <slot name="actions" />
      </div>
    </template>
  </UModal>
</template>
