/** CSV の文字。, " 改行を含む値は " で囲み、" は "" にする。行の区切りは Excel に合わせて CRLF */
export function toCsv(rows: string[][]): string {
  return rows.map((row) => row.map(cell).join(",")).join("\r\n") + "\r\n";
}

function cell(value: string): string {
  return /[",\r\n]/.test(value) ? `"${value.replaceAll('"', '""')}"` : value;
}
