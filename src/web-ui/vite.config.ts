import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

const gateway = 'http://localhost:5080'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    port: 5173,
    // Fail instead of moving to 5174, because Blob Storage CORS allows only this origin.
    strictPort: true,
    // The browser sees one origin, so the gateway needs no CORS policy.
    proxy: {
      '/api': gateway,
      '/dev': gateway,
      '/hubs': { target: gateway, ws: true },
    },
  },
})