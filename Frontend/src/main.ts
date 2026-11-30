import { createApp } from 'vue'
import PrimeVue from 'primevue/config'
import Aura from '@primeuix/themes/aura'
import App from './App.vue'

// The theme is injected as CSS at runtime, so no stylesheet import is needed.
createApp(App).use(PrimeVue, { theme: { preset: Aura } }).mount('#app')
