import type { AssemblyRunSummary, Cost, Part } from './api'

/** What new amounts start with. The user can change it. */
export const usualCurrency = 'PLN'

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
 * What each board that wasn't set aside costs once the run is done. Boards that were set aside make the
 * others more expensive. Empty if there is no such board, or no price.
 */
export function boardCostText({ boards, setAside, expectedCost }: Pick<AssemblyRunSummary, 'boards' | 'setAside' | 'expectedCost'>) {
  const good = boards - setAside
  if (!good) return ''
  return costText({
    ...expectedCost,
    totals: expectedCost.totals.map((total) => ({ ...total, amount: total.amount / good })),
  })
}

/** What several things cost together. */
export function addCosts(costs: Cost[]): Cost {
  const totals = new Map<string, number>()
  for (const { amount, currency } of costs.flatMap((cost) => cost.totals))
    totals.set(currency, (totals.get(currency) ?? 0) + amount)
  return {
    totals: [...totals].sort().map(([currency, amount]) => ({ currency, amount })),
    isEstimated: costs.some((cost) => cost.isEstimated),
    withoutPrice: costs.reduce((sum, cost) => sum + cost.withoutPrice, 0),
  }
}

/** What the server estimates the cost from as long as the user didn't enter a price. */
export const listedPrice = (vendors: Pick<Part['vendors'][number], 'unitPrice' | 'currency'>[]) =>
  vendors.find((vendor) => vendor.unitPrice !== null)

/** Today where the user is, such as "2026-06-29". */
export function today() {
  const now = new Date()
  return [now.getFullYear(), now.getMonth() + 1, now.getDate()].map((part) => String(part).padStart(2, '0')).join('-')
}

/** A day such as "2026-06-29" the way the user writes it. Not a moment, so the time zone must not change it. */
export const dateText = (date: string) => new Date(`${date}T00:00:00`).toLocaleDateString()
