<script setup lang="ts">
import UModal from '@nuxt/ui/components/Modal.vue'

const open = defineModel<boolean>('open', { default: false })

defineProps<{ title: string; description?: string }>()
</script>

<template>
  <UModal v-model:open="open" :title="title" :description="description" :close="false" :ui="{ content: 'max-w-md' }">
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
