import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

// Aspire injects the service addresses; the fallbacks match each launchSettings.json.
const cases = process.env['services__cases-api__http__0'] ?? 'http://localhost:5214';
const triage = process.env['services__triage-api__http__0'] ?? 'http://localhost:5186';

export default defineConfig({
  plugins: [react()],
  server: {
    port: Number(process.env.PORT) || 5173,
    // Same origin for the browser, so the APIs need no CORS configuration.
    proxy: {
      '/api/procedures': triage,
      '/api/cases': cases,
    },
  },
  test: {
    environment: 'jsdom',
  },
});
