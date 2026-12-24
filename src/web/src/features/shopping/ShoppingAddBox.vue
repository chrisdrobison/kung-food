<script setup lang="ts">
import { computed } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'

const text = defineModel<string>({ default: '' })

defineProps<{ loading: boolean; quiet?: boolean }>()
const emit = defineEmits<{ add: [] }>()

const typed = computed(() => text.value.trim() !== '')
</script>

<template>
  <form class="flex items-center gap-2 [--kf-control:3rem]" novalidate @submit.prevent="emit('add')">
    <div class="min-w-0 flex-1">
      <AppField v-model="text" label="Add an item" hide-label icon="lucide:plus" placeholder="Add an item" name="shopping-item" autocomplete="off" data-shopping-add />
    </div>
    <AppButton v-if="typed" type="submit" :variant="quiet ? 'secondary' : 'primary'" label="Add" :loading="loading" data-shopping-add-submit />
  </form>
</template>
