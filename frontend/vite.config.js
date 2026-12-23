import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// The API is reached through this proxy, so the browser sees one origin (no CORS in dev).
const apiTarget = process.env.API_PROXY_TARGET ?? 'http://localhost:5080';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: { '/api': apiTarget, '/health': apiTarget },
  },
});
