<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { NewMenu } from '@/api'
import { isDate, localDate } from '@/features/planning/weekDates'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { defaultServeTime, nameMaxLength } from './menus'

const props = defineProps<{
  /** The menu being edited; none makes a new one. */
  menu?: NewMenu
  /** Whether the menu was kept. */
  save: (menu: NewMenu) => Promise<boolean>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const name = ref('')
const date = ref('')
const serveTime = ref(defaultServeTime)
const nameError = ref<string | undefined>()
const dateError = ref<string | undefined>()
const timeError = ref<string | undefined>()
const working = ref(false)

const editing = computed(() => !!props.menu)

watch(
  open,
  (now) => {
    if (!now) return
    name.value = props.menu?.name ?? ''
    date.value = props.menu?.date ?? localDate()
    serveTime.value = props.menu?.serveTime ?? defaultServeTime
    nameError.value = dateError.value = timeError.value = undefined
  },
  { immediate: true },
)

async function submit() {
  if (working.value) return
  nameError.value = dateError.value = timeError.value = undefined
  const cleaned = name.value.trim().replace(/\s+/g, ' ')
  if (!cleaned) nameError.value = 'Give the menu a name.'
  else if (cleaned.length > nameMaxLength) nameError.value = `A menu's name is at most ${nameMaxLength} characters.`
  if (!isDate(date.value)) dateError.value = 'Choose the day.'
  if (!/^([01]\d|2[0-3]):[0-5]\d$/.test(serveTime.value)) timeError.value = 'Choose the time to serve.'
  if (nameError.value || dateError.value || timeError.value) return
  working.value = true
  try {
    if (await props.save({ name: cleaned, date: date.value, serveTime: serveTime.value })) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" :title="editing ? 'Edit menu' : 'New menu'">
    <form id="menu-form" class="space-y-4" data-menu-form novalidate @submit.prevent="submit">
      <AppField v-model="name" label="Name" name="menu-name" autocomplete="off" :error="nameError" data-menu-name />
      <AppField v-model="date" label="Day" name="menu-date" type="date" :error="dateError" data-menu-date />
      <AppField v-model="serveTime" label="Serve at" name="menu-time" type="time" :error="timeError" data-menu-time />
      <AppAlert v-if="problem" data-menu-problem>{{ problem }}</AppAlert>
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="open = false" />
      <AppButton type="submit" form="menu-form" :label="editing ? 'Save' : 'Create'" :loading="working" data-menu-save />
    </template>
  </AppDialog>
</template>
