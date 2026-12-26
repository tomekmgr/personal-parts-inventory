import { expect, test } from '@playwright/test'

test('sells finished boards and puts them back', async ({ page }) => {
  const name = `Sold board ${Date.now()}`
  const project = await (
    await page.request.post('/api/projects', { data: { name, lines: [], sellPrice: 60, sellCurrency: 'PLN' } })
  ).json()
  await page.request.post('/api/finished-boards', {
    data: { projectId: project.id, quantity: 3, finishedOn: '2019-01-02', cost: 20, currency: 'PLN' },
  })

  await page.goto('/finished')
  const stock = page.locator('details').filter({ hasText: name })
  if ((await stock.getAttribute('open')) === null) await stock.locator('summary').click()
  await stock.getByRole('link', { name: `Sell ${name}` }).click()

  const form = page.getByRole('form', { name: 'Add a sale' })
  await expect(form.getByLabel('Price per board')).toHaveValue('60')
  await form.getByLabel('Boards').fill('2')
  await form.getByLabel('Sold on').fill('2019-05-06')
  await form.getByLabel('Commission, shipping').fill('10')
  await form.getByRole('button', { name: 'Add sale' }).click()

  // The page follows the sale to its year.
  await expect(page.getByLabel('Year')).toHaveValue('2019')
  const row = page.getByRole('row').filter({ hasText: name })
  await expect(row).toContainText('120.00 PLN')
  await expect(row).toContainText('70.00 PLN')
  await expect(form.getByLabel('Project')).toContainText(`${name} (1 in stock)`)

  await row.getByRole('button', { name: /^Remove/ }).click()
  await page.getByRole('button', { name: 'Remove sale' }).click()
  await expect(row).toHaveCount(0)
  await expect(form.getByLabel('Project')).toContainText(`${name} (3 in stock)`)

  await page.request.delete(`/api/projects/${project.id}`)
})
