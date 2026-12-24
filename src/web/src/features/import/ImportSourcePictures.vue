<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { buildSourcePictureAddress } from './importPhoto'
import ImportSourcePicture from './ImportSourcePicture.vue'

/** The pictures a draft was read from, one under the other, each asked for once the one before it has arrived or failed. */
const props = defineProps<{ importId: string; count: number }>()

/** Undefined until the household is known, null when it could not be found out. */
const householdId = ref<string | null>()
async function findHousehold() {
  householdId.value = undefined
  householdId.value = await useHouseholdStore().resolve().catch(() => null)
}
onMounted(findHousehold)

const reached = ref(0)
const findAddress = (index: number) =>
  householdId.value && index <= reached.value ? buildSourcePictureAddress(householdId.value, props.importId, index) : undefined
</script>

<template>
  <div class="space-y-4">
    <ImportSourcePicture
      v-for="(_, index) in count"
      :key="index"
      :src="findAddress(index)"
      :label="count === 1 ? 'Your photo' : `Photo ${index + 1} of ${count}`"
      :unavailable="householdId === null"
      @settled="reached = Math.max(reached, index + 1)"
      @retry="householdId === null && findHousehold()"
    />
  </div>
</template>
