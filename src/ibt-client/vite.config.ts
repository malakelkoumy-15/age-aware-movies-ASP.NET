import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  // The API puts http://localhost:3000 inside the login link, so the site must run there.
  server: { port: 3000, strictPort: true },
})
