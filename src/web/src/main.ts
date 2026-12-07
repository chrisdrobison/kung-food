import { createApp } from 'vue'
import { createPinia } from 'pinia'
import { uiPlugin } from '@/ui/plugin'
import App from './App.vue'
import { router } from './router'
import './style.css'

createApp(App).use(createPinia()).use(router).use(uiPlugin).mount('#app')
