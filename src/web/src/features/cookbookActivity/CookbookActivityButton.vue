<script setup lang="ts">
import { computed } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import { formatNavAccessibleName, whatsNew } from './cookbookActivityText'
import { useCookbookActivity } from './useCookbookActivity'

/** Says how much is new in a cookbook and asks the page to open its What's new panel. */
const props = defineProps<{ cookbookId: string }>()
const emit = defineEmits<{ open: [] }>()

const activity = useCookbookActivity()
const count = computed(() => activity.getCount(props.cookbookId))
</script>

<template>
  <div>
    <AppButton variant="secondary" icon="lucide:bell" :aria-label="count > 0 ? formatNavAccessibleName(whatsNew, count) : whatsNew" data-activity-open @click="emit('open')">
      {{ whatsNew }}
      <span v-if="count > 0" class="min-w-5.5 rounded-full bg-cook px-1.5 text-center text-sm leading-5.5 text-(--kf-on-cook)" data-activity-new-count>{{ count }}</span>
    </AppButton>
  </div>
</template>
