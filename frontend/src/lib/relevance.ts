function storedName(value: string | null): string {
  // SQLite LOWER only handles ASCII. The computed columns also fold Ç and Ë.
  return (value ?? "")
    .replace(/[A-Z]/g, (letter) => letter.toLowerCase())
    .replace(/[çÇ]/g, "c")
    .replace(/[ëË]/g, "e");
}

function queryName(value: string): string {
  return storedName(value.toLowerCase().trim()).replace(/[%_\\\p{Cc}]/gu, "");
}

export function splitByRelevance<T extends { emri: string | null; mbiemri: string | null }>(
  items: readonly T[],
  searchEmri: string,
  searchMbiemri: string
): { exact: T[]; similar: T[] } {
  const emri = queryName(searchEmri);
  const mbiemri = queryName(searchMbiemri);
  const exact: T[] = [];
  const similar: T[] = [];

  for (const item of items) {
    const matches =
      (emri || mbiemri) &&
      (!emri || storedName(item.emri) === emri) &&
      (!mbiemri || storedName(item.mbiemri) === mbiemri);
    (matches ? exact : similar).push(item);
  }

  return { exact, similar };
}
