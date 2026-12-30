import { expect, test } from '@playwright/test'

test('shows what a year brought in', async ({ page }) => {
  const name = `Balance board ${Date.now()}`
  const project = await (await page.request.post('/api/projects', { data: { name, lines: [] } })).json()
  await page.request.post('/api/finished-boards', {
    data: { projectId: project.id, quantity: 2, finishedOn: '2018-01-02', cost: 20, currency: 'PLN' },
  })
  await page.request.post('/api/sales', {
    data: { projectId: project.id, quantity: 2, details: { soldOn: '2018-05-06', unitPrice: 60, currency: 'PLN', fee: 10 } },
  })

  await page.goto('/')
  await page.getByRole('button', { name: 'Money', exact: true }).click()
  await page.getByRole('link', { name: 'Balance', exact: true }).click()
  await page.getByLabel('Year').selectOption('2018')
  await expect(page.getByRole('row').filter({ hasText: 'May' })).toBeVisible()
  const row = page.getByRole('row').filter({ hasText: name })
  await expect(row).toContainText('2 boards')
  await expect(row).toContainText('70.00 PLN')

  const { entries } = await (await page.request.get('/api/sales?year=2018')).json()
  await page.request.delete(`/api/sales/${entries.find((sale: { projectId: string }) => sale.projectId === project.id).id}`)
  for (const board of await (await page.request.get('/api/finished-boards')).json())
    if (board.projectId === project.id) await page.request.delete(`/api/finished-boards/${board.id}`)
  await page.request.delete(`/api/projects/${project.id}`)
})
