<script setup lang="ts">
import { computed, onMounted, useId, watch } from 'vue'
import type { PantryUseRowDetail } from '@/api'
import CookLogFields from '@/features/cookLog/CookLogFields.vue'
import { needsConnection } from '@/features/cookLog/cookLogSource'
import type { CookLogForm } from '@/features/cookLog/useCookLogForm'
import AppButton from '@/ui/AppButton.vue'
import CookStage from './CookStage.vue'

const props = defineProps<{
  form: CookLogForm
  recipeId: string
  subtitle: string
  blocked: boolean
  wide: boolean
  animated: boolean
  refresh: () => void
}>()
const emit = defineEmits<{ saved: [left: PantryUseRowDetail[]]; later: [] }>()
const formId = useId()

/** Reads the household once, and again only while it has not been read. */
const readHousehold = () => {
  if (!props.blocked && !props.form.loadingEaters && props.form.rows.length === 0) void props.form.prepare()
}
onMounted(readHousehold)
watch(() => props.blocked, readHousehold)

const fieldsShown = computed(() => !props.blocked || props.form.rows.length > 0)

async function save() {
  if (props.blocked) return
  const left = await props.form.save(props.refresh)
  if (left) emit('saved', left)
}
</script>

<template>
  <CookStage content="how" :animated="animated">
    <h1 tabindex="-1" class="text-[2rem] outline-none lg:text-[3.25rem]" data-cook-heading>How was it?</h1>
    <p class="mt-1 mb-4 text-lg break-words text-ink-muted">{{ subtitle }}</p>
    <p v-if="blocked" class="mb-4 font-semibold" data-cooked-this-offline>{{ needsConnection }}</p>
    <CookLogFields v-if="fieldsShown" brief :model-value="form" :recipe-id="recipeId" :form-id="formId" @submit="save" />
    <template #timers><slot name="timers" /></template>
    <template #foot>
      <div class="flex gap-3">
        <AppButton v-if="!wide" class="min-h-15! min-w-24" variant="secondary" label="Later" :disabled="form.working" data-cook-later @click="emit('later')" />
        <AppButton type="submit" :form="fieldsShown ? formId : undefined" class="min-h-15! flex-1 lg:max-w-50" label="Save" :loading="form.working" :disabled="blocked || form.loadingEaters" data-cook-log-save />
        <AppButton v-if="wide" class="min-h-15! min-w-24" variant="secondary" label="Later" :disabled="form.working" data-cook-later @click="emit('later')" />
      </div>
    </template>
  </CookStage>
</template>
