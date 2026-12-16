<script setup lang="ts">
import { computed, ref, watch } from 'vue'

const props = defineProps<{
  alt: string
  width: number
  height: number
  avif?: string
  webp?: string
  src?: string
  sizes?: string
  /** A small picture painted behind the photo until it arrives, or when it cannot be fetched. */
  placeholder?: string | null
  /** A square crop that fills its box instead of the photo's own shape. */
  square?: boolean
  /** A fixed-shape banner (4:3, 16:9 from the md breakpoint, at most 24rem tall) that the photo fills. */
  banner?: boolean
  /** Fills a box the parent sizes, cropping the photo to it. */
  fill?: boolean
  lazy?: boolean
}>()

const broken = ref(false)
watch(
  () => props.src,
  () => (broken.value = false),
)

const shown = computed(() => Boolean(props.src) && !broken.value)
const cropped = computed(() => props.square || props.banner || props.fill)
const box = computed(() => ({
  aspectRatio: props.banner || props.fill ? undefined : props.square ? '1 / 1' : `${props.width} / ${props.height}`,
  backgroundImage: props.placeholder ? `url("${props.placeholder}")` : undefined,
}))
</script>

<template>
  <span data-photo-box class="block overflow-hidden bg-sunken bg-cover bg-center" :class="banner ? 'aspect-4/3 max-h-96 w-full md:aspect-video' : fill ? 'size-full' : ''" :style="box">
    <picture v-if="shown">
      <source v-if="avif" type="image/avif" :srcset="avif" :sizes="sizes" />
      <source v-if="webp" type="image/webp" :srcset="webp" :sizes="sizes" />
      <img
        :src="src"
        :alt="alt"
        :width="width"
        :height="height"
        :loading="lazy ? 'lazy' : undefined"
        decoding="async"
        :class="cropped ? 'size-full object-cover' : 'h-full w-full'"
        @error="broken = true"
      />
    </picture>
  </span>
</template>
