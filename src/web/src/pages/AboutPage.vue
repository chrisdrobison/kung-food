<script setup lang="ts">
import AppAccordion from '@/ui/AppAccordion.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'

const items = [{ label: 'What is Kung Food?', content: 'Household recipes, meal planning, pantry and shopping.' }]
</script>

<template>
  <div class="p-6">
    <h1 class="flex items-center gap-2 text-title font-semibold"><AppIcon name="lucide:info" />About</h1>
    <AppAccordion class="mt-4 max-w-xl" :items="items" />
    <AppButton class="mt-4" variant="secondary" icon="lucide:house" label="Home" to="/" />
  </div>
</template>
