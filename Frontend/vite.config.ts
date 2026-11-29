import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

// https://vite.dev/config/
export default defineConfig({
  plugins: [vue()],
  // The API's CORS policy allows exactly this origin, so the port must not drift.
  server: { port: 5173, strictPort: true },
})
