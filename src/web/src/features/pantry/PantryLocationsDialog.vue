<script setup lang="ts">
import { computed, ref } from 'vue'
import type { PantryLocationDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'

const props = defineProps<{ locations: PantryLocationDetail[]; locked: boolean }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ rename: [id: string, name: string]; move: [ids: string[]]; remove: [id: string] }>()

const renaming = ref<string | null>(null)
const name = ref('')
const asking = ref<PantryLocationDetail | null>(null)

const title = computed(() => (asking.value ? 'Remove a location' : 'Locations'))

function startRename(location: PantryLocationDetail) {
  renaming.value = location.id
  name.value = location.name
}

function saveRename(id: string) {
  emit('rename', id, name.value)
  renaming.value = null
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

const foods = (count: number) => `${count} ${count === 1 ? 'food' : 'foods'}`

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
      Remove {{ asking.name }} and the {{ foods(asking.stock.length) }} in it?
    </p>
    <ul v-else class="divide-y divide-line">
      <li
        v-for="(location, index) in locations"
        :key="location.id"
        class="space-y-2 py-3"
        data-pantry-location-row
        :data-location-id="location.id"
      >
        <form v-if="renaming === location.id" class="space-y-2" novalidate @submit.prevent="saveRename(location.id)">
          <AppField v-model="name" :label="`Name of ${location.name}`" name="pantry-location-name" autocomplete="off" compact :disabled="locked" />
          <div class="flex gap-2">
            <AppButton type="submit" label="Save" :disabled="locked" data-pantry-location-rename-save />
            <AppButton variant="quiet" label="Cancel" @click="renaming = null" />
          </div>
        </form>
        <template v-else>
          <p class="break-words font-medium">{{ location.name }}</p>
          <div class="flex flex-wrap gap-2">
            <AppButton variant="secondary" label="Rename" :aria-label="`Rename ${location.name}`" :disabled="locked" data-pantry-location-rename @click="startRename(location)" />
            <AppButton variant="secondary" label="Up" :aria-label="`Move ${location.name} up`" :disabled="locked || index === 0" data-pantry-location-up @click="move(index, -1)" />
            <AppButton variant="secondary" label="Down" :aria-label="`Move ${location.name} down`" :disabled="locked || index === locations.length - 1" data-pantry-location-down @click="move(index, 1)" />
            <AppButton variant="secondary" label="Remove" :aria-label="`Remove ${location.name}`" :disabled="locked" data-pantry-location-remove @click="remove(location)" />
          </div>
        </template>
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
