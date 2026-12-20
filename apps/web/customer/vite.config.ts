import { readFileSync } from 'node:fs'
import { Agent } from 'node:https'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'
import tailwindcss from '@tailwindcss/vite'

const devCertificate = process.env.SHOPZA_DEV_CERT_PATH
const apiProxy = {
  target: process.env.SHOPZA_API_TARGET ?? 'https://localhost:7213',
  agent: new Agent({
    ca: devCertificate ? readFileSync(devCertificate) : undefined,
  }),
  secure: true,
}

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    port: 5173,
    proxy: {
      '/api': apiProxy,
      '/health': apiProxy,
    },
  },
})
