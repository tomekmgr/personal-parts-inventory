import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from './App.vue'
import { createAppRouter } from './router'

async function openWith(fetchMock: typeof fetch) {
  vi.stubGlobal('fetch', fetchMock)
  const router = createAppRouter(createMemoryHistory())
  await router.push('/')
  const page = mount(App, { global: { plugins: [router] } })
  await flushPromises()
  return page.find('[role=status]').text()
}

afterEach(() => vi.unstubAllGlobals())

test('says when everything is connected', async () => {
  const text = await openWith(async () => Response.json({ databaseReachable: true }))
  expect(text).toBe('The app is running and connected to the database.')
})

test('says when the database is unreachable', async () => {
  const text = await openWith(async () => Response.json({ databaseReachable: false }))
  expect(text).toContain("can't reach the database")
})

test('says when the server is unreachable', async () => {
  const text = await openWith(async () => {
    throw new TypeError('Failed to fetch')
  })
  expect(text).toContain("Can't reach the server")
})
