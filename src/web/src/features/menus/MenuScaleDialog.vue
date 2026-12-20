<script setup lang="ts">
import { ref, watch } from 'vue'
import type { Fraction, MenuDishDetail } from '@/api'
import { fractionOfScale, scaleText } from '@/features/cookLog/cookLog'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'

const props = defineProps<{
  dish: MenuDishDetail
  /** Whether the scale was kept. */
  save: (scale: Fraction) => Promise<boolean>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const scaleInput = ref('1')
const scaleError = ref<string | undefined>()
const working = ref(false)

watch(
  open,
  (now) => {
    if (!now) return
    scaleInput.value = scaleText(props.dish.scale)
    scaleError.value = undefined
  },
  { immediate: true },
)

async function submit() {
  if (working.value) return
  scaleError.value = undefined
  const fraction = fractionOfScale(scaleInput.value)
  if (!fraction) {
    scaleError.value = 'Enter the scale as a whole number or a fraction, such as 2 or 1/2.'
    return
  }
  working.value = true
  try {
    if (await props.save(fraction)) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" :title="`Scale of ${dish.title}`">
    <form id="menu-scale-form" class="space-y-4" data-menu-scale-form novalidate @submit.prevent="submit">
      <AppField v-model="scaleInput" label="Scale" name="scale" :error="scaleError" data-menu-scale />
      <AppAlert v-if="problem" data-menu-problem>{{ problem }}</AppAlert>
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <AppButton type="submit" form="menu-scale-form" label="Save" :loading="working" data-menu-scale-save />
    </template>
  </AppDialog>
</template>
