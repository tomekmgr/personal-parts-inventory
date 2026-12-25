import type { AssemblyRunSummary, Cost, Part } from './api'

/** The price of one piece. Small parts cost fractions of a cent. */
export const priceText = (amount: number, currency: string) =>
  `${amount.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 6 })} ${currency}`

/** Such as "about 12.30 EUR + 4.00 PLN". Empty if no price is known. */
export function costText({ totals, isEstimated }: Pick<Cost, 'totals' | 'isEstimated'>) {
  const text = totals
    .map(({ amount, currency }) => {
      const digits = amount > 0 && amount < 0.1 ? 4 : 2
      return `${amount.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: digits })} ${currency}`
    })
    .join(' + ')
  return text && isEstimated ? `about ${text}` : text
}

/**
 * What each finished board cost, once no board is open any more. Boards that were set aside make the
 * finished ones more expensive. Empty until then.
 */
export function boardCostText({ boards, finished, setAside, cost }: Omit<AssemblyRunSummary, 'id' | 'projectId' | 'projectName' | 'createdAt'>) {
  if (!finished || finished + setAside < boards) return ''
  return costText({ ...cost, totals: cost.totals.map((total) => ({ ...total, amount: total.amount / finished })) })
}

/** What the server estimates the cost from as long as the user didn't enter a price. */
export const listedPrice = (vendors: Pick<Part['vendors'][number], 'unitPrice' | 'currency'>[]) =>
  vendors.find((vendor) => vendor.unitPrice !== null)
