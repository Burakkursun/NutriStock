import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

// NutriStock Web Paneli (Faz 2)
// Dev'de API çağrıları /api → localhost:5175'e proxy'lenir; böylece
// tarayıcıda CORS derdi olmaz ve prod'da aynı origin'den servis edilebilir.
export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://localhost:5175',
        changeOrigin: true,
      },
    },
  },
})
