import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'

test('plans a project and lists what to order', async ({ page }) => {
  const id = Date.now()
  const part = await (
    await page.request.post('/api/parts', {
      data: { name: `Test part ${id}`, quantityInStock: 5, averageCost: 0.5, costCurrency: 'EUR', vendors: [{ vendorName: 'TME', sku: `TEST-${id}` }] },
    })
  ).json()
  const project = await (
    await page.request.post('/api/projects', {
      data: { name: `Test board ${id}`, lines: [{ quantity: 2, partId: part.id }] },
    })
  ).json()

  await page.goto('/')
  const row = page.getByRole('row').filter({ has: page.getByRole('link', { name: project.name }) })
  await expect(row.getByRole('cell').nth(1)).toHaveText('2')

  await row.getByRole('spinbutton').fill('4')
  await row.getByRole('spinbutton').press('Enter')
  await expect(row.getByText('1 part missing for all 4')).toBeVisible()
  const order = page.getByRole('row').filter({ hasText: part.name }).filter({ hasText: project.name }).last()
  await expect(order.getByRole('cell').nth(5)).toHaveText('3')
  await expect(order.getByRole('cell').last()).toHaveText('about 1.50 EUR')
  await expect(row.getByText('For all 4: 4.00 EUR cost')).toBeVisible()

  await page.getByText('Order at TME').click()
  await expect(page.getByLabel('Order list for TME')).toHaveValue(new RegExp(`^TEST-${id};3$`, 'm'))
  const download = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download CSV' }).click()
  const file = await download
  expect(file.suggestedFilename()).toBe('tme-order.csv')
  expect(await readFile(await file.path(), 'utf8')).toContain(`TEST-${id};3\n`)

  // The plan is still there after a reload.
  await page.reload()
  await expect(row.getByRole('spinbutton')).toHaveValue('4')

  await page.request.delete(`/api/projects/${project.id}`)
  await page.request.delete(`/api/parts/${part.id}`)
})
