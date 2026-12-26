import type { FinishedBoard } from '../api'

export interface ProjectStock {
  /** Tells projects apart. One that was deleted has no id any more, only its name. */
  key: string
  projectId: string | null
  projectName: string
  /** Never empty. The oldest comes first. */
  boards: FinishedBoard[]
}

/** The boards that are in stock, by project. */
export function stockByProject(boards: FinishedBoard[]): ProjectStock[] {
  const stocks = new Map<string, ProjectStock>()
  for (const board of boards) {
    if (board.left) continue
    const { projectId, projectName } = board
    const key = projectId ?? projectName
    if (!stocks.has(key)) stocks.set(key, { key, projectId, projectName, boards: [] })
    stocks.get(key)!.boards.push(board)
  }
  return [...stocks.values()].sort((a, b) => a.projectName.localeCompare(b.projectName))
}
