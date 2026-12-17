<script setup lang="ts">
import { computed } from 'vue'
import USlideover from '@nuxt/ui/components/Slideover.vue'

const open = defineModel<boolean>('open', { default: false })

const props = defineProps<{
  title: string
  portal?: string
  /** Where focus goes when the sheet closes, instead of back to what opened it; return nothing to use the default. */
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
  <USlideover
    v-model:open="open"
    :title="title"
    side="bottom"
    :portal="portal ?? true"
    :content="content"
    :ui="{ content: 'mx-auto max-w-xl rounded-t-lg', close: 'kf-hit absolute! min-h-(--kf-control-sm) min-w-(--kf-control-sm)' }"
  >
    <template #body>
      <slot />
    </template>
  </USlideover>
</template>
