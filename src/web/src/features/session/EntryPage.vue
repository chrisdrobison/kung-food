<script setup lang="ts">
import caprese from '@/assets/table/caprese.svg'
import curry from '@/assets/table/curry.svg'
import gnocchi from '@/assets/table/gnocchi.svg'
import BaoMark from '@/layout/BaoMark.vue'
</script>

<template>
  <div class="kf-entry flex min-h-dvh flex-col lg:flex-row" data-entry-page>
    <div
      class="relative h-[calc(212px+env(safe-area-inset-top))] shrink-0 overflow-hidden bg-bar pt-[calc(1.5rem+env(safe-area-inset-top))] pl-[max(1.25rem,env(safe-area-inset-left))] text-white max-lg:[@media(max-height:479px)]:h-[calc(88px+env(safe-area-inset-top))] lg:sticky lg:top-0 lg:h-dvh lg:w-1/2 lg:self-start lg:pt-[calc(2.75rem+env(safe-area-inset-top))] lg:pl-[max(3rem,env(safe-area-inset-left))]"
    >
      <div class="absolute inset-0 max-lg:[@media(max-height:479px)]:hidden" aria-hidden="true">
        <span class="absolute top-[calc(26px+env(safe-area-inset-top))] right-[-58px] size-[250px] overflow-hidden rounded-full shadow-[0_11px_27px_rgb(0_0_0/0.38)] lg:top-24 lg:right-[-150px] lg:size-[520px] lg:shadow-[0_23px_57px_rgb(0_0_0/0.38)]">
          <img :src="curry" alt="" class="absolute top-[-12.4%] left-[-35.9%] h-[124.9%] w-[166.5%] max-w-none object-cover" />
        </span>
        <span class="absolute top-[214px] left-[-96px] hidden size-[330px] overflow-hidden rounded-full shadow-[0_15px_36px_rgb(0_0_0/0.38)] lg:block">
          <img :src="gnocchi" alt="" class="absolute top-[-10%] left-[-28%] h-[120%] w-[160%] max-w-none object-cover" />
        </span>
        <span class="absolute bottom-[-52px] left-[84px] size-32 overflow-hidden rounded-full shadow-[0_5px_14px_rgb(0_0_0/0.38)] lg:bottom-[-72px] lg:left-32 lg:size-[300px] lg:shadow-[0_13px_33px_rgb(0_0_0/0.38)]">
          <img :src="caprese" alt="" class="absolute top-[-9.4%] left-[-29.2%] h-[118.8%] w-[158.4%] max-w-none object-cover" />
        </span>
      </div>
      <p class="relative flex items-center gap-[9px] font-heading text-[26px] leading-none font-extrabold tracking-[-0.025em] lg:gap-3 lg:text-[38px] [&>svg]:size-11 lg:[&>svg]:size-16">
        <BaoMark />
        Kung Food
      </p>
    </div>
    <div
      class="flex min-w-0 flex-1 justify-center pt-6.5 pr-[max(1.25rem,env(safe-area-inset-right))] pb-[max(1.5rem,env(safe-area-inset-bottom))] pl-[max(1.25rem,env(safe-area-inset-left))] lg:items-center lg:py-12 lg:pr-[max(2.5rem,env(safe-area-inset-right))] lg:pl-10"
    >
      <div class="flex w-full max-w-[400px] flex-col gap-5 break-words lg:gap-6">
        <slot />
      </div>
    </div>
  </div>
</template>
