<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import type { PantryUseForm } from './usePantryUse'

const props = defineProps<{ form: PantryUseForm; primaryFirst?: boolean; large?: boolean }>()
const emit = defineEmits<{ close: [] }>()

async function finish() {
  if (await props.form.finish()) emit('close')
}
</script>

<template>
  <AppButton variant="secondary" label="Skip" :class="[large && 'min-h-15! min-w-22', primaryFirst && 'order-last']" :disabled="form.working" data-pantry-use-skip @click="emit('close')" />
  <AppButton label="Done" :class="large ? 'min-h-15! flex-1 lg:max-w-50' : 'flex-1'" :loading="form.working" data-pantry-use-done @click="finish" />
</template>
