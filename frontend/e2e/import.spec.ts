import { expect, test } from '@playwright/test'

test('importing needs a TME key, which Settings asks for', async ({ page }) => {
  await page.goto('/parts')
  await page.getByRole('link', { name: 'Import from TME' }).click()
  await expect(page.getByRole('heading', { name: 'Import parts from TME' })).toBeVisible()

  await page.getByRole('link', { name: 'Settings', exact: true }).click()
  await expect(page.getByLabel('Token')).toBeVisible()
  await expect(page.getByLabel('Application secret')).toBeVisible()
})
