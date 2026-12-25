import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api/oms': {
        target: 'http://localhost:5093',
        changeOrigin: true,
      },
      '/api/risk': {
        target: 'http://localhost:5000',
        changeOrigin: true,
      },
      '/api/compliance': {
        target: 'http://localhost:5035',
        changeOrigin: true,
      },
      '/api/pricing': {
        target: 'http://localhost:5024',
        changeOrigin: true,
      },
      '/api/reference-data': {
        target: 'http://localhost:5075',
        changeOrigin: true,
      },
      '/api/settlement': {
        target: 'http://localhost:5052',
        changeOrigin: true,
      },
      '/api/strategy-engine': {
        target: 'http://localhost:5041',
        changeOrigin: true,
      },
      '/api/analytics': {
        target: 'http://localhost:5015',
        changeOrigin: true,
      },
    },
  },
})
