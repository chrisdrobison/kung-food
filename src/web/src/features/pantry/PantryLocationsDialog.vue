<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import type { PantryLocationDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'

const props = defineProps<{ locations: PantryLocationDetail[]; locked: boolean }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ rename: [id: string, name: string]; move: [ids: string[]]; remove: [id: string] }>()

const renaming = ref<string | null>(null)
const name = ref('')
const asking = ref<PantryLocationDetail | null>(null)

const title = computed(() => (asking.value ? 'Remove a location' : 'Locations'))

const list = ref<HTMLElement | null>(null)
async function focusIn(id: string, what: string) {
  await nextTick()
  list.value?.querySelector<HTMLElement>(`[data-location-id="${id}"] ${what}`)?.focus()
}

function startRename(location: PantryLocationDetail) {
  renaming.value = location.id
  name.value = location.name
  void focusIn(location.id, 'input')
}

function endRename(id: string) {
  renaming.value = null
  void focusIn(id, 'button')
}

function saveRename(id: string) {
  emit('rename', id, name.value)
  endRename(id)
}

function move(index: number, by: number) {
  const ids = props.locations.map((location) => location.id)
  const [id] = ids.splice(index, 1)
  ids.splice(index + by, 0, id!)
  emit('move', ids)
}

function remove(location: PantryLocationDetail) {
  if (location.stock.length > 0) asking.value = location
  else emit('remove', location.id)
}

function confirm() {
  if (asking.value) emit('remove', asking.value.id)
  asking.value = null
}

function buildLocationMenu(location: PantryLocationDetail, index: number): MenuItem[] {
  return [
    { label: 'Rename', disabled: props.locked, data: { 'data-pantry-location-rename': '' }, onSelect: () => startRename(location) },
    { label: 'Move up', disabled: props.locked || index === 0, data: { 'data-pantry-location-up': '' }, onSelect: () => move(index, -1) },
    { label: 'Move down', disabled: props.locked || index === props.locations.length - 1, data: { 'data-pantry-location-down': '' }, onSelect: () => move(index, 1) },
    { label: 'Remove', danger: true, disabled: props.locked, data: { 'data-pantry-location-remove': '' }, onSelect: () => remove(location) },
  ]
}

const formatFoodCount = (count: number) => `${count} ${count === 1 ? 'item' : 'items'}`

function update(value: boolean) {
  open.value = value
  if (!value) {
    asking.value = null
    renaming.value = null
  }
}
</script>

<template>
  <AppDialog :open="open" :title="title" @update:open="update">
    <p v-if="asking" data-pantry-location-confirm>
      Remove {{ asking.name }} and the {{ formatFoodCount(asking.stock.length) }} in it?
    </p>
    <ul v-else ref="list" class="divide-y divide-line">
      <li
        v-for="(location, index) in locations"
        :key="location.id"
        class="py-1"
        data-pantry-location-row
        :data-location-id="location.id"
      >
        <form v-if="renaming === location.id" class="space-y-2" novalidate @submit.prevent="saveRename(location.id)">
          <AppField v-model="name" :label="`Name of ${location.name}`" name="pantry-location-name" autocomplete="off" :disabled="locked" />
          <div class="flex gap-2">
            <AppButton type="submit" variant="secondary" label="Save" :disabled="locked" data-pantry-location-rename-save />
            <AppButton variant="quiet" label="Cancel" @click="endRename(location.id)" />
          </div>
        </form>
        <div v-else class="flex min-h-(--kf-row) items-center gap-2">
          <p class="min-w-0 flex-1 font-medium [overflow-wrap:anywhere]">{{ location.name }}</p>
          <AppMenu :label="`More for ${location.name}`" :items="buildLocationMenu(location, index)">
            <template #trigger><AppIconButton icon="lucide:ellipsis" :label="`More for ${location.name}`" /></template>
          </AppMenu>
        </div>
      </li>
    </ul>
    <template #actions>
      <template v-if="asking">
        <AppButton variant="quiet" label="Keep it" data-pantry-location-remove-cancel @click="asking = null" />
        <AppButton variant="danger" :label="`Remove ${asking.name}`" :disabled="locked" data-pantry-location-remove-confirm @click="confirm" />
      </template>
      <AppButton v-else variant="primary" label="Done" data-pantry-locations-done @click="update(false)" />
    </template>
  </AppDialog>
</template>
