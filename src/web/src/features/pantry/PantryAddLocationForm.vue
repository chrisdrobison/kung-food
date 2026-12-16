<script setup lang="ts">
import { ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'

defineProps<{ working: boolean; offline: boolean }>()
const emit = defineEmits<{ add: [name: string, done: () => void] }>()

const name = ref('')

function submit() {
  if (name.value.trim()) emit('add', name.value, () => (name.value = ''))
}
</script>

<template>
  <form class="flex items-end gap-2" novalidate @submit.prevent="submit">
    <div class="min-w-0 flex-1">
      <AppField v-model="name" label="New location" name="pantry-location" autocomplete="off" :disabled="offline" />
    </div>
    <AppButton type="submit" label="Add a location" :loading="working" :disabled="offline" data-pantry-add-location />
  </form>
</template>
