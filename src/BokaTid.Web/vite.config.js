import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// I utveckling skickas alla anrop till /api vidare till backend (ASP.NET Core).
// Då slipper webbläsaren CORS- och certifikatproblem. Ändra adressen med VITE_API_PROXY om API:t körs någon annanstans.
const apiTarget = process.env.VITE_API_PROXY ?? 'https://localhost:7180'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      '/api': { target: apiTarget, changeOrigin: true, secure: false },
      '/health': { target: apiTarget, changeOrigin: true, secure: false },
    },
  },
})
