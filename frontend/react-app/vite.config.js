import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig, loadEnv } from 'vite'

// В бандл попадает только публичный путь API. Секреты бэкенда сюда не класть:
// Vite вшивает каждую переменную VITE_* в JavaScript, который скачивает браузер.
function assertProductionClientEnv(mode) {
  if (mode !== 'production') return

  const fromFiles = loadEnv(mode, process.cwd(), 'VITE_')
  const keys = new Set([
    ...Object.keys(fromFiles),
    ...Object.keys(process.env).filter((key) => key.startsWith('VITE_')),
  ])
  const forbidden = [...keys].filter((key) => key !== 'VITE_API_URL')
  if (forbidden.length > 0) {
    throw new Error(
      `Сборка остановлена: ${forbidden.join(', ')} попали бы в браузер. Разрешён только VITE_API_URL.`,
    )
  }

  const apiUrl = process.env.VITE_API_URL || fromFiles.VITE_API_URL || '/api'
  if (!apiUrl.startsWith('/')) {
    throw new Error(
      'В production VITE_API_URL должен быть относительным путём /api. Фронт и API живут на одном origin.',
    )
  }
}

// https://vite.dev/config/
export default defineConfig(({ mode }) => {
  assertProductionClientEnv(mode)

  return {
    plugins: [react(), tailwindcss()],
    server: {
      host: '127.0.0.1',
      proxy: {
        '/api': {
          target: process.env.API_PROXY_TARGET || 'http://localhost:8080',
          changeOrigin: true,
        },
      },
    },
  }
})
