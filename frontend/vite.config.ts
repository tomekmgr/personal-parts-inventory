import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [vue()],
  server: {
    proxy: { '/api': 'http://localhost:5080' },
  },
  // The licenses of the packages in the build ask for their text to go along with every copy.
  build: { license: { fileName: 'licenses.txt' } },
  test: {
    environment: 'jsdom',
    include: ['src/**/*.test.ts'],
  },
})
