import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from './App.vue'
import { createAppRouter } from './router'

async function open(path: string) {
  const router = createAppRouter(createMemoryHistory())
  await router.push(path)
  // Only the menu matters here, so the pages stay empty.
  const page = mount(App, { global: { plugins: [router], stubs: { RouterView: true } }, attachTo: document.body })
  const group = (name: string) => page.findAll('nav button').find((button) => button.text() === name)!
  const openGroups = () =>
    page.findAll('nav button').filter((button) => button.attributes('aria-expanded') === 'true').map((button) => button.text())
  const here = () => page.findAll('nav .here').map((item) => item.text())
  return { page, router, group, openGroups, here }
}

beforeEach(() => vi.stubGlobal('fetch', vi.fn<typeof fetch>()))
afterEach(() => {
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

test('opens one group at a time, and closes it after a choice', async () => {
  const { page, router, group, openGroups } = await open('/')
  expect(openGroups()).toEqual([])
  expect(page.find('#menu-Build').isVisible()).toBe(false)

  await group('Build').trigger('click')
  expect(page.find('#menu-Build').text()).toBe('ProjectsAssemblyFinished')
  expect(page.find('#menu-Build').isVisible()).toBe(true)

  await group('Money').trigger('click')
  expect(openGroups()).toEqual(['Money'])

  await page.find('#menu-Money a[href="/spending"]').trigger('click')
  await flushPromises()
  expect(router.currentRoute.value.path).toBe('/spending')
  expect(openGroups()).toEqual([])
})

test('closes a group with a second press, a press outside, Escape, or when the focus leaves', async () => {
  const { page, group, openGroups } = await open('/')
  const build = group('Build')

  await build.trigger('click')
  await build.trigger('click')
  expect(openGroups()).toEqual([])

  await build.trigger('click')
  await page.find('main').trigger('pointerdown')
  expect(openGroups()).toEqual([])

  await build.trigger('click')
  const link = page.find<HTMLElement>('#menu-Build a')
  link.element.focus()
  expect(openGroups()).toEqual(['Build'])
  await link.trigger('keydown', { key: 'Escape' })
  expect(openGroups()).toEqual([])
  expect(document.activeElement).toBe(build.element)

  await build.trigger('click')
  page.find<HTMLElement>('[aria-controls="menu-Money"]').element.focus()
  await flushPromises()
  expect(openGroups()).toEqual([])
})

test('stays open when only the search in the address changes, and closes on another page', async () => {
  const { router, group, openGroups } = await open('/parts')
  await group('Money').trigger('click')
  await router.replace('/parts?search=cap')
  await flushPromises()
  expect(openGroups()).toEqual(['Money'])

  await router.push('/scan')
  await flushPromises()
  expect(openGroups()).toEqual([])
})

test('marks the page you are on, and the group that holds it', async () => {
  expect((await open('/')).here()).toEqual(['Dashboard'])
  expect((await open('/parts/new')).here()).toEqual(['Parts'])
  expect((await open('/projects/some-id')).here()).toEqual(['Build', 'Projects'])
  expect((await open('/settings')).here()).toEqual(['Settings'])
})
