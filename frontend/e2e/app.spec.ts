import { expect, test } from '@playwright/test'

test('the frontend, API and database work together', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByRole('status')).toHaveText('The app is running and connected to the database.')
})
