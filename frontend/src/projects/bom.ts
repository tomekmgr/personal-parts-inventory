/** What a column of a bill of materials can hold. */
export const fields = ['references', 'quantity', 'value', 'footprint', 'partNumber', 'dnp'] as const
export type Field = (typeof fields)[number]

/** For each field, the index of its column. Null when the file has no such column. */
export type Columns = Record<Field, number | null>

export interface Bom {
  header: string[]
  rows: string[][]
}

export interface BomLine {
  references: string
  value: string
  footprint: string
  partNumber: string
  quantity: number
  /** Every web address on the line, whichever column it is in. One cell can hold several. */
  links: string[]
}

// KiCad names its own columns, but users can rename them and add more. In order of preference.
const usualNames: Record<Field, string[]> = {
  references: ['reference', 'references', 'ref', 'refs', 'designator', 'designators', 'refdes'],
  quantity: ['qty', 'quantity', 'qnty', 'count', 'quantityperpcb', 'amount'],
  value: ['value', 'val', 'comment'],
  footprint: ['footprint', 'package'],
  partNumber: [
    'mpn',
    'manufacturerpartnumber',
    'manufacturerpartno',
    'mfrpn',
    'mfrpartnumber',
    'mfrpart',
    'mfgpartnumber',
    'partnumber',
    'partno',
    'item',
    'tme',
    'tmesymbol',
    'sku',
    'part',
  ],
  dnp: ['dnp', 'donotpopulate', 'dnf', 'donotfit'],
}

const simplify = (name: string) => name.toLowerCase().replace(/[^\p{L}\p{N}]/gu, '')

/** KiCad writes "~" for an empty field. */
const clean = (cell: string | undefined) => (cell === undefined || cell.trim() === '~' ? '' : cell.trim())

const linkPattern = /https?:\/\/.*?(?=[\s,;]+https?:\/\/|\s|$)/gi
const linksIn = (cell: string) => [...new Set(cell.match(linkPattern) ?? [])]

/** Reads a CSV file, separated by commas, semicolons or tabs. */
export function readBom(text: string): Bom {
  const content = text.replace(/^\uFEFF/, '')
  // The separator is the one that splits the file into the most cells per row at its header.
  return [',', ';', '\t']
    .map((separator) => withHeader(readCells(content, separator)))
    .reduce((a, b) => (b.header.length > a.header.length ? b : a))
}

/** Finds the header. Older KiCad exports start with a few lines about the file. */
function withHeader(rows: string[][]): Bom {
  const start = Math.max(
    0,
    rows.findIndex((row) => row.length > 1 && guessColumns(row).references !== null),
  )
  const [header = [], ...rest] = rows.slice(start)
  return { header: header.map((name) => name.trim()), rows: rest }
}

function readCells(text: string, separator: string): string[][] {
  const rows: string[][] = []
  let row: string[] = []
  let cell = ''
  let quoted = false
  const endRow = () => {
    row.push(cell)
    if (row.some((c) => c.trim())) rows.push(row)
    row = []
    cell = ''
  }
  for (let i = 0; i < text.length; i++) {
    const char = text[i]!
    if (quoted) {
      if (char !== '"') cell += char
      else if (text[i + 1] === '"') cell += text[++i]
      else quoted = false
    } else if (char === '"' && !cell.trim()) {
      cell = ''
      quoted = true
    } else if (char === separator) {
      row.push(cell)
      cell = ''
    } else if (char === '\n') endRow()
    else if (char !== '\r') cell += char
  }
  endRow()
  return rows
}

/** Guesses what each column holds from its name. The user can correct it. */
export function guessColumns(header: string[], rows: string[][] = []): Columns {
  const names = header.map(simplify)
  const find = (field: Field) => {
    for (const name of usualNames[field]) {
      const index = names.indexOf(name)
      // A column named after a shop can hold links to it. Those are read from any column.
      if (index >= 0 && !(field === 'partNumber' && rows.some((row) => linksIn(row[index] ?? '').length))) return index
    }
    return null
  }
  return Object.fromEntries(fields.map((field) => [field, find(field)])) as Columns
}

/**
 * Turns the rows into lines. Leaves out rows marked "do not populate", and returns their references.
 * Rows that differ only in their references become one line, for files that list each component.
 * A row whose cell has one link for each reference becomes a line for each. Returns those references as `split`.
 */
export function readLines({ rows }: Bom, columns: Columns): { lines: BomLine[]; leftOut: string[]; split: string[] } {
  const lines = new Map<string, BomLine>()
  const leftOut: string[] = []
  const split: string[] = []
  const add = (line: BomLine) => {
    const key = JSON.stringify([line.value, line.footprint, line.partNumber, line.links])
    const same = lines.get(key)
    if (same && line.references && same.references) {
      same.references += `,${line.references}`
      same.quantity += line.quantity
    } else lines.set(same ? `${key}${lines.size}` : key, line)
  }

  for (const row of rows) {
    const cell = (field: Field) => clean(columns[field] === null ? undefined : row[columns[field]])
    const references = cell('references')
    const value = cell('value')
    const partNumber = linksIn(cell('partNumber')).length ? '' : cell('partNumber')
    if (!references && !value && !partNumber) continue

    if (cell('dnp') && !/^(0|no?|false)$/i.test(cell('dnp'))) {
      leftOut.push(references || value || partNumber)
      continue
    }

    const line: BomLine = {
      references,
      value,
      footprint: cell('footprint'),
      partNumber,
      quantity: readQuantity(cell('quantity'), references),
      links: [...new Set(row.flatMap(linksIn))],
    }
    const parts = listReferences(references)
    const linkEach = row.map(linksIn).find((links) => links.length > 1 && links.length === parts.length)
    if (linkEach && line.quantity === parts.length) {
      split.push(references)
      const shared = line.links.filter((link) => !linkEach.includes(link))
      parts.forEach((part, index) =>
        add({ ...line, references: part, quantity: 1, links: [linkEach[index]!, ...shared] }),
      )
    } else add(line)
  }
  return { lines: [...lines.values()], leftOut, split }
}

const listReferences = (references: string) => references.split(/[\s,;]+/).filter(Boolean)

/** The quantity, or else the number of references. */
function readQuantity(quantity: string, references: string) {
  const amount = Number(quantity)
  if (quantity && Number.isInteger(amount) && amount > 0) return amount
  return Math.max(1, listReferences(references).length)
}
