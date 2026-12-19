import type { TabType } from "@/types/kerko";

export type Search =
  | { type: "person"; emri: string; mbiemri: string }
  | { type: "targa"; targa: string }
  | { type: "telefon"; telefon: string };

export function readSearch(params: Pick<URLSearchParams, "get">): Search | null {
  const targa = params.get("targa");
  if (targa) return { type: "targa", targa };
  const telefon = params.get("telefon");
  if (telefon) return { type: "telefon", telefon };
  const emri = params.get("emri") ?? "";
  const mbiemri = params.get("mbiemri") ?? "";
  return emri || mbiemri ? { type: "person", emri, mbiemri } : null;
}

export function resultTab(search: Search, pagingTab?: TabType): TabType {
  if (search.type === "targa") return "targat";
  if (search.type === "telefon") return "patronazhist";
  return pagingTab ?? "person";
}

// Own requests per mounted page. Even a transport that ignores abort cannot
// publish stale data, errors or loading state after a new search or clear.
export class SearchSession {
  private current?: AbortController;

  cancel() {
    this.current?.abort();
    this.current = undefined;
  }

  async run<T>(
    request: (signal: AbortSignal) => Promise<T>,
    onResult: (value: T) => void,
    onError: (error: unknown) => void,
    onFinish: () => void
  ) {
    this.cancel();
    const controller = new AbortController();
    this.current = controller;
    const { signal } = controller;
    try {
      const value = await request(signal);
      if (!signal.aborted) onResult(value);
    } catch (error) {
      if (!signal.aborted) onError(error);
    } finally {
      if (!signal.aborted) {
        this.current = undefined;
        onFinish();
      }
    }
  }
}
