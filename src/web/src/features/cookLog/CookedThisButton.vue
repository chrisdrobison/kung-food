<script setup lang="ts">
import { computed, ref } from 'vue'
import { useOnline } from '@/features/export/useOnline'
import AppButton from '@/ui/AppButton.vue'
import CookLogDialog from './CookLogDialog.vue'
import { needsConnection } from './cookLogSource'
import { useCookLog } from './useCookLog'

const props = defineProps<{
  recipeId: string
  scale: string
  offline?: boolean
  portal?: string
  variant?: 'primary' | 'secondary' | 'quiet'
  large?: boolean
  label?: string
  describedby?: string
}>()

const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const open = ref(false)
const { refreshAfterChange } = useCookLog(props.recipeId)
const noteId = props.describedby ?? `cooked-this-note-${props.recipeId}`
</script>

<template>
  <span class="inline-flex flex-col" :class="{ 'w-full': large }">
    <AppButton
      :variant="variant ?? 'secondary'"
      :class="large ? 'min-h-14! text-lg' : ''"
      :label="label ?? 'I cooked this'"
      :disabled="blocked"
      :aria-describedby="blocked ? noteId : undefined"
      data-cooked-this
      @click="open = true"
    />
    <span v-if="blocked && !describedby" :id="noteId" class="text-sm text-ink-muted" data-cooked-this-offline>{{ needsConnection }}</span>
    <CookLogDialog v-model:open="open" :recipe-id="recipeId" :scale="scale" :portal="portal" @saved="refreshAfterChange" />
  </span>
</template>
