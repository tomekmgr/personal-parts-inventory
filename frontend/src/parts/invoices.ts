import type { InvoiceItem } from '../api'

export interface InvoiceLine extends InvoiceItem {
  /** Null if it isn't a whole number of pieces, such as 1.5 m of wire. */
  quantity: number | null
  /** What one piece cost with VAT. */
  grossPrice: number | null
  currency: string
  /** Such as "2026-06-29". */
  issued: string
  /** Delivery costs money, but isn't a part. */
  isDelivery: boolean
}

/** The columns that TME names in the first line of its file. */
const columns = {
  invoiceNumber: 'Invoice number',
  itemNumber: 'Item no.',
  orderNumber: 'Order number',
  sku: 'TME Symbol',
  manufacturerPartNumber: 'Manufacturer part number',
  manufacturer: 'Manufacturer',
  description: 'Short product description',
  quantity: 'Ordered quantity',
  grossPrice: 'Gross price',
  currency: 'Currency',
  issued: 'Date of issue',
} as const

const separator = '";"'

/**
 * Reads the CSV file with invoices from TME's website, without corrections.
 * Null if the file is something else.
 *
 * This isn't a usual CSV reader, because TME doesn't escape quotes: a 0.91" display ends its cell too
 * early for one. All cells are quoted, so only a quote, a semicolon and a quote separate two cells.
 */
export function readInvoiceFile(text: string): InvoiceLine[] | null {
  const [header = [], ...rows] = text
    .replace(/^\uFEFF/, '')
    .trim()
    .split(/\r?\n(?=")/)
    .map((line) => line.trim().replace(/^"|"$/g, '').split(separator))
  const names = header.map((name) => name.trim().toLowerCase())
  const indexes = Object.entries(columns).map(([field, name]) => [field, names.indexOf(name.toLowerCase())] as const)
  if (indexes.some(([, index]) => index < 0)) return null

  return rows
    .map((row) => {
      const cells = Object.fromEntries(
        indexes.map(([field, index]) => [field, (row[index] ?? '').replaceAll('""', '"').trim()]),
      ) as Record<keyof typeof columns, string>
      const quantity = readNumber(cells.quantity)
      return {
        ...cells,
        quantity: Number.isInteger(quantity) ? quantity : null,
        grossPrice: readNumber(cells.grossPrice),
        isDelivery: /^DELIVERY/i.test(cells.sku),
      }
    })
    .filter((line) => line.sku && (line.quantity === null || line.quantity > 0))
}

/** TME writes "1234,50". Null if there is no number. */
function readNumber(text: string) {
  const compact = text.replace(/\s/g, '')
  const number = Number(compact.includes(',') ? compact.replaceAll('.', '').replace(',', '.') : compact)
  return compact && Number.isFinite(number) ? number : null
}

/** Takes VAT off a price. Small parts cost fractions of a cent, so it keeps six digits. */
export const withoutVat = (price: number, percent: number) => Number((price / (1 + percent / 100)).toFixed(6))
