import { expect, test } from '@playwright/test'

test('a long list is split into pages, and saving a part goes back to the same page', async ({ page }) => {
  const tag = `Paged ${Date.now()}`
  const names = Array.from({ length: 23 }, (_, i) => `${tag} ${String(i + 1).padStart(2, '0')}`)
  const ids: string[] = []
  try {
    for (const name of names) {
      const created = await page.request.post('/api/parts', { data: { name, quantityInStock: 1, vendors: [] } })
      ids.push((await created.json()).id)
    }

    await page.goto('/parts')
    await page.getByLabel('Search parts').fill(tag)
    // The search starts a moment after typing, and the list could have 23 parts without it too.
    await expect(page).toHaveURL(/search=Paged/)
    await expect(page.getByRole('status')).toHaveText('23 parts')
    await expect(page.getByRole('row')).toHaveCount(1 + 20)

    await page.getByRole('button', { name: 'Next' }).click()
    await expect(page.getByText('Page 2 of 2')).toBeVisible()
    await expect(page.getByRole('row')).toHaveCount(1 + 3)
    await expect(page.getByLabel('Search parts')).toBeInViewport()

    await page.getByRole('link', { name: names[21] }).click()
    await page.getByLabel('Quantity in stock').fill('7')
    await page.getByRole('button', { name: 'Save part' }).click()
    await expect(page.getByText('Page 2 of 2')).toBeVisible()
    await expect(page.getByRole('row').filter({ hasText: names[21] })).toContainText('7')

    await page.getByLabel('Parts per page').selectOption('50')
    await expect(page.getByRole('row')).toHaveCount(1 + 23)
    await page.reload()
    await expect(page.getByRole('row')).toHaveCount(1 + 23)
  } finally {
    await Promise.all(ids.map((id) => page.request.delete(`/api/parts/${id}`)))
  }
})
