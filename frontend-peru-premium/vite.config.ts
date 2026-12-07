import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    port: 5174,
    strictPort: false,
    proxy: {
      '/api': {
        target: process.env.VITE_DEV_PROXY_TARGET || 'http://localhost:5194',
        changeOrigin: true,
        secure: false,
      },
      '/health': {
        target: process.env.VITE_DEV_PROXY_TARGET || 'http://localhost:5194',
        changeOrigin: true,
        secure: false,
      },
      '/openapi': {
        target: process.env.VITE_DEV_PROXY_TARGET || 'http://localhost:5194',
        changeOrigin: true,
        secure: false,
      },
      '/swagger': {
        target: process.env.VITE_DEV_PROXY_TARGET || 'http://localhost:5194',
        changeOrigin: true,
        secure: false,
      },
    },
  },
  build: {
    rollupOptions: {
      output: {
        manualChunks: {
          'vendor-react': ['react', 'react-dom', 'react-router-dom'],
          'vendor-icons': ['lucide-react'],
        },
      },
    },
  },
  test: {
    globals: true,
    environment: 'jsdom',
    setupFiles: './src/test/setup.ts',
    exclude: ['**/node_modules/**', '**/dist/**', 'e2e/**'],
  },
});
