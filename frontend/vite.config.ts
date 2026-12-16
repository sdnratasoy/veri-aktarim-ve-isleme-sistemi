import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// Geliştirme sırasında /api isteklerini yerel API'ye (docker-compose veya dotnet run) yönlendirir.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://localhost:8080',
        changeOrigin: true
      }
    }
  }
});
