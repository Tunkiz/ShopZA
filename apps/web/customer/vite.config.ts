import { readFileSync } from 'node:fs'
import { Agent } from 'node:https'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'
import tailwindcss from '@tailwindcss/vite'

const devCertificate = process.env.SHOPZA_DEV_CERT_PATH
const apiTarget = process.env.SHOPZA_API_TARGET ?? 'https://localhost:7213'
const apiProxy = apiTarget.startsWith('https://')
  ? {
      target: apiTarget,
      agent: new Agent({
        ca: devCertificate ? readFileSync(devCertificate) : undefined,
      }),
      secure: true,
    }
  : { target: apiTarget }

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
