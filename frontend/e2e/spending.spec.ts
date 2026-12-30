import { expect, test } from '@playwright/test'

test('adds, corrects and removes spending', async ({ page }) => {
  const name = `Tubing ${Date.now()}`
  await page.goto('/')
  await page.getByRole('button', { name: 'Money', exact: true }).click()
  await page.getByRole('link', { name: 'Spending' }).click()
  const form = page.getByRole('form', { name: 'Add spending' })
  await form.getByLabel('Spent on').fill(name)
  await form.getByLabel('Amount').fill('30.5')
  await form.getByRole('button', { name: 'Add' }).click()

  const row = page.getByRole('row').filter({ hasText: name })
  await expect(row).toContainText('30.50 PLN')
  await row.getByRole('button', { name: 'Edit' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Amount').fill('25')
  await dialog.getByLabel('Date').fill('2019-05-06')
  await dialog.getByRole('button', { name: 'Save' }).click()

  // The page follows it to its new year.
  await expect(page.getByLabel('Year')).toHaveValue('2019')
  await expect(row).toContainText('25.00 PLN')
  await row.getByRole('button', { name: 'Remove' }).click()
  await page.getByRole('button', { name: 'Remove spending' }).click()
  await expect(row).toHaveCount(0)
})
