<script setup lang="ts">
import { nextTick, ref, useTemplateRef } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import PantryFoodSearch from './PantryFoodSearch.vue'

const props = defineProps<{
  name: string
  locked: boolean
  /** Makes the own item the food, and says whether it did. */
  link: (foodId: string) => Promise<boolean>
}>()

const root = useTemplateRef<HTMLElement>('root')
const choosing = ref(false)
let pending = false

async function open() {
  choosing.value = true
  await nextTick()
  root.value?.querySelector<HTMLInputElement>('input[type="search"]')?.focus()
}

async function cancel() {
  choosing.value = false
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-pantry-link]')?.focus()
}

async function choose(foodId: string) {
  if (pending || props.locked) return
  pending = true
  try {
    await props.link(foodId)
  } finally {
    pending = false
  }
}
</script>

<template>
  <div ref="root">
    <AppButton v-if="!choosing" variant="secondary" label="Choose a food" :disabled="locked" data-pantry-link @click="open" />
    <div v-else class="space-y-2" data-pantry-link-search>
      <PantryFoodSearch label="Food" action="Use" :action-for="(food) => `Use ${food} for ${name}`" :held="[]" :start="name" @choose="(food) => choose(food.id!)" />
      <AppButton variant="quiet" label="Cancel" @click="cancel" />
    </div>
  </div>
</template>
