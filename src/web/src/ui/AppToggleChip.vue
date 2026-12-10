<script setup lang="ts">
import UButton from '@nuxt/ui/components/Button.vue'

defineProps<{ label: string; pressed: boolean; count?: number }>()

const emit = defineEmits<{ toggle: [] }>()
</script>

<template>
  <UButton
    type="button"
    :aria-pressed="pressed"
    :aria-label="count === undefined ? undefined : `${label} (${count})`"
    :color="pressed ? 'primary' : 'neutral'"
    :variant="pressed ? 'solid' : 'outline'"
    size="lg"
    class="min-h-11 min-w-11 justify-center"
    @click="emit('toggle')"
  >
    <span class="break-words">{{ label }}</span>
    <span v-if="count !== undefined" class="tabular-nums opacity-80">{{ count }}</span>
  </UButton>
</template>
