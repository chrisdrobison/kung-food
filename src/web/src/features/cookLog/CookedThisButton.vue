<script setup lang="ts">
import { computed, ref } from 'vue'
import type { CookLogPlannedMeal } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import AppButton from '@/ui/AppButton.vue'
import CookLogDialog from './CookLogDialog.vue'
import { needsConnection } from './cookLogSource'
import { useCookLog } from './useCookLog'

const props = defineProps<{
  recipeId: string
  recipeTitle: string
  scale: string
  offline?: boolean
  portal?: string
  plannedMeal?: CookLogPlannedMeal
}>()
const emit = defineEmits<{ saved: [] }>()

const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const open = ref(false)
const { refreshAfterChange } = useCookLog(props.recipeId)

function finishSave() {
  emit('saved')
  void refreshAfterChange()
}
const noteId = `cooked-this-note-${props.recipeId}`
</script>

<template>
  <span class="inline-flex w-full flex-col">
    <AppButton variant="secondary" class="min-h-14! text-lg" label="I cooked this" :disabled="blocked" :aria-describedby="blocked ? noteId : undefined" data-cooked-this @click="open = true" />
    <span v-if="blocked" :id="noteId" class="text-sm text-ink-muted" data-cooked-this-offline>{{ needsConnection }}</span>
    <CookLogDialog v-model:open="open" :recipe-id="recipeId" :recipe-title="recipeTitle" :scale="scale" :planned-meal="plannedMeal" :portal="portal" @saved="finishSave" />
  </span>
</template>
