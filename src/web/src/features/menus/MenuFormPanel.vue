<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { NewMenu } from '@/api'
import { isDate } from '@/features/planning/weekDates'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { defaultPeople, defaultServeTime, maxPeople, nameMaxLength } from './menus'

/** The side panel that makes a menu or changes one. */
const props = defineProps<{
  /** The menu being edited; none makes a new one. */
  menu?: NewMenu
  online: boolean
  /** Whether the menu was kept. */
  save: (menu: NewMenu) => Promise<boolean>
}>()
const open = defineModel<boolean>('open', { default: false })

const name = ref('')
const date = ref('')
const serveTime = ref(defaultServeTime)
const people = ref('')
const nameError = ref<string | undefined>()
const dateError = ref<string | undefined>()
const timeError = ref<string | undefined>()
const peopleError = ref<string | undefined>()
const working = ref(false)

const editing = computed(() => !!props.menu)

watch(
  open,
  (now) => {
    if (!now) return
    name.value = props.menu?.name ?? ''
    date.value = props.menu?.date ?? ''
    serveTime.value = props.menu?.serveTime ?? defaultServeTime
    people.value = props.menu ? String(props.menu.people ?? '') : String(defaultPeople)
    nameError.value = dateError.value = timeError.value = peopleError.value = undefined
  },
  { immediate: true },
)

async function submit() {
  if (working.value || !props.online) return
  nameError.value = dateError.value = timeError.value = peopleError.value = undefined
  const cleaned = name.value.trim().replace(/\s+/g, ' ')
  if (!cleaned) nameError.value = 'Give the menu a name.'
  else if (cleaned.length > nameMaxLength) nameError.value = `A menu's name is at most ${nameMaxLength} characters.`
  if (!isDate(date.value)) dateError.value = 'Choose the day.'
  if (!/^([01]\d|2[0-3]):[0-5]\d$/.test(serveTime.value)) timeError.value = 'Choose the time to serve.'
  const typed = String(people.value).trim()
  const count = typed === '' ? undefined : Number(typed)
  if (count !== undefined && !(/^\d+$/.test(typed) && count >= 1 && count <= maxPeople)) peopleError.value = `Enter how many people, from 1 to ${maxPeople}.`
  if (nameError.value || dateError.value || timeError.value || peopleError.value) return
  working.value = true
  try {
    if (await props.save({ name: cleaned, date: date.value, serveTime: serveTime.value, people: count })) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppSidePanel v-model:open="open" beside :title="editing ? 'Edit menu' : 'New menu'">
    <form id="menu-form" class="space-y-4" data-menu-form novalidate @submit.prevent="submit">
      <AppField v-model="name" label="Name" name="menu-name" autocomplete="off" :error="nameError" />
      <AppField v-model="date" label="Day" name="menu-date" type="date" :error="dateError" />
      <div class="grid grid-cols-2 items-start gap-3">
        <AppField v-model="serveTime" label="Serve at" name="menu-time" type="time" :error="timeError" />
        <AppField v-model="people" label="People" name="menu-people" inputmode="numeric" autocomplete="off" :error="peopleError" />
      </div>
      <p v-if="editing" class="text-sm text-ink-muted">Dishes that serve everyone change with it.</p>
    </form>
    <template #foot>
      <AppButton type="submit" form="menu-form" class="flex-1" :label="editing ? 'Save' : 'Make it'" :loading="working" :disabled="!online" data-menu-save />
      <AppButton variant="secondary" label="Cancel" :disabled="working" data-menu-cancel @click="open = false" />
    </template>
  </AppSidePanel>
</template>
