<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import type { LowLine } from './pantryLowLine'

defineProps<{ line: LowLine; disabled: boolean }>()
const emit = defineEmits<{ add: [names: string[]] }>()
</script>

<template>
  <div class="flex flex-wrap items-center gap-x-5 gap-y-3 rounded-[14px] bg-tint px-4 py-3.5 md:px-6 md:py-4" data-pantry-low>
    <p class="mr-auto" data-pantry-low-words><strong>{{ line.count }}</strong>{{ line.rest }}</p>
    <AppButton v-if="line.button" variant="secondary" icon="lucide:shopping-cart" :label="line.button" :disabled="disabled" data-pantry-low-add @click="emit('add', line.add)" />
  </div>
</template>
