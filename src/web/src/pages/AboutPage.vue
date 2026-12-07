<script setup lang="ts">
import AppAccordion from '@/ui/AppAccordion.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'

const items = [{ label: 'What is Kung Food?', content: 'Household recipes, meal planning, pantry and shopping.' }]
</script>

<template>
  <main class="p-6">
    <section class="max-w-xl rounded-lg border border-line bg-surface p-6">
      <h1 class="flex items-center gap-2 text-2xl font-semibold"><AppIcon name="lucide:info" />About</h1>
      <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
      <AppAccordion class="mt-4" :items="items" />
      <AppButton class="mt-4" icon="lucide:house" label="Home" to="/" />
    </section>
  </main>
</template>
