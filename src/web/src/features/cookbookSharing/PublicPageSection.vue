<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import { useOnline } from '@/features/export/useOnline'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { publicPageHeading, publicPageInfo, publicPageLine, turnOffQuestion, turnOffWarning } from './sharingWords'
import { usePublicPage } from './usePublicPage'

const props = defineProps<{ cookbookId: string; active: boolean }>()

const online = useOnline()
const root = ref<HTMLElement | null>(null)
const asking = ref(false)
const { link, loaded, working, problem, announcement, load, turnOn, turnOff, copy, reset } = usePublicPage(props.cookbookId)
useErrorToast(() => (loaded.value ? problem.value : null))

watch(
  () => props.active,
  (now) => {
    if (now && online.value) void load()
    if (!now) {
      reset()
      asking.value = false
    }
  },
  { immediate: true },
)

async function turnOnAndShow() {
  await turnOn()
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-public-page-link]')?.focus()
}

async function confirmOff() {
  await turnOff()
  asking.value = false
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-public-page-on]')?.focus()
}

const copyLink = () => copy(root.value?.querySelector<HTMLInputElement>('[data-public-page-link]') ?? null)
</script>

<template>
  <section ref="root" class="space-y-3" aria-labelledby="public-page-heading" data-public-page>
    <p class="sr-only" role="status" aria-live="polite" data-public-page-announcement>{{ announcement }}</p>
    <h3 id="public-page-heading" class="font-semibold">{{ publicPageHeading }}</h3>
    <div class="flex items-center gap-1">
      <p>{{ publicPageLine }}</p>
      <AppInfo label="About the public page"><p>{{ publicPageInfo }}</p></AppInfo>
    </div>

    <AppAlert v-if="problem && !loaded" data-public-page-problem>{{ problem }}</AppAlert>

    <template v-if="loaded || !online">
      <div v-if="link" class="space-y-3" data-public-page-made>
        <AppField label="Public link" :model-value="link" readonly autocomplete="off" :input-attrs="{ 'data-public-page-link': '' }" />
        <div class="flex flex-wrap gap-2">
          <AppButton variant="secondary" label="Copy link" data-public-page-copy @click="copyLink" />
          <AppButton variant="secondary" label="Open page" external new-tab :to="link" data-public-page-open />
          <AppButton
            variant="quiet"
            label="Turn off"
            :disabled="!online || working"
            :aria-describedby="online ? undefined : 'cookbook-share-offline'"
            data-public-page-off
            @click="asking = true"
          />
        </div>
      </div>
      <AppButton
        v-else
        label="Turn on"
        :disabled="!online"
        :loading="working"
        :aria-describedby="online ? undefined : 'cookbook-share-offline'"
        data-public-page-on
        @click="turnOnAndShow"
      />
    </template>

    <AppDialog v-model:open="asking" :title="turnOffQuestion">
      <p data-public-page-warning>{{ turnOffWarning }}</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" @click="asking = false" />
        <AppButton variant="danger" label="Turn off" :loading="working" :disabled="!online" data-public-page-off-confirm @click="confirmOff" />
      </template>
    </AppDialog>
  </section>
</template>
