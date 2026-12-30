import { expect, test } from '@playwright/test'

const header =
  '"Invoice number";"KSeFID";"Item no.";"Order number";"TME Symbol";"customer symbol";"Ordered quantity";"Unit";"Gross price";"Gross item value";"Currency";"Date of issue";"Term of payment";"Payment method";"Delivery method";"Parcel number";"Bill of lading number";"Bill of lading date";"Manufacturer";"Manufacturer part number";"Short product description"'

test('import an invoice, and find it left out the second time', async ({ page }) => {
  const number = `INV-${Date.now()}`
  const line = (item: number, sku: string, quantity: number, price: string) =>
    `"${number}";"";"${item}";"${number}";"${sku}";"";"${quantity}";"pcs";"${price}";"1,00";"PLN";"2026-01-10";"2026-01-10";"Card";"";"";"";"";"ACME";"${sku}";"Display ${sku}; 0.91"; white"`
  const file = {
    name: 'invoices.csv',
    mimeType: 'text/csv',
    buffer: Buffer.from([header, line(1, number, 100, '1,23000'), line(2, 'DELIVERY_AUTO', 1, '17,10000')].join('\n')),
  }

  await page.goto('/parts')
  await page.getByRole('link', { name: 'Import invoices' }).click()
  await page.getByLabel('CSV file with invoices').setInputFiles(file)
  await expect(page.getByText(`Display ${number}; 0.91"; white`)).toBeVisible()
  await expect(page.getByText('Prices are with VAT')).toBeVisible()
  await expect(page.getByText('1.23 PLN')).toBeVisible()
  await page.getByLabel(`Location of ${number}`).fill('Drawer 3')
  await expect(page.getByLabel(`Add the delivery of invoice ${number}`)).toBeChecked()
  await page.getByRole('button', { name: 'Add 1 item to stock and 1 delivery cost' }).click()

  await expect(page).toHaveURL(/\/parts$/)
  await page.getByLabel('Search parts').fill(number)
  const row = page.getByRole('row').filter({ hasText: number })
  await expect(row).toContainText('Drawer 3')
  await expect(row).toContainText('100')

  await page.getByRole('link', { name: 'Import invoices' }).click()
  await page.getByLabel('CSV file with invoices').setInputFiles(file)
  await expect(page.getByText('1 item of this file is left out')).toBeVisible()

  await page.goto('/parts')
  await page.getByLabel('Search parts').fill(number)
  await page.getByRole('button', { name: `Remove Display ${number}` }).click()
  await page.getByRole('button', { name: 'Remove part' }).click()
  await expect(page.getByRole('link', { name: number })).toBeHidden()

  // The money is spent, even without the part. It counts on the day of the invoice.
  await page.getByRole('button', { name: 'Money', exact: true }).click()
  await page.getByRole('link', { name: 'Spending' }).click()
  await page.getByLabel('Year').selectOption('2026')
  const spent = page.getByRole('row').filter({ hasText: number })
  await page.locator('details.month').evaluateAll((months) => months.forEach((month) => month.setAttribute('open', '')))
  await expect(spent.filter({ hasText: 'Delivery' })).toContainText('17.10 PLN')
  await expect(spent.filter({ hasText: 'no longer in your inventory' })).toContainText('123.00 PLN')
  for (const left of [1, 0]) {
    await spent.first().getByRole('button', { name: 'Remove' }).click()
    await page.getByRole('button', { name: 'Remove spending' }).click()
    await page.locator('details.month').evaluateAll((months) => months.forEach((month) => month.setAttribute('open', '')))
    await expect(spent).toHaveCount(left)
  }
})
